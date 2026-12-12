package com.paneldeck.aida;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.net.ConnectivityManager;
import android.net.Network;
import java.util.concurrent.Semaphore;
import java.util.concurrent.TimeUnit;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.SharedPreferences;
import android.os.BatteryManager;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import org.json.JSONObject;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.Executors;
import java.util.concurrent.ExecutorService;

/** Normal LAN HTTP/SSE, with no ADB dependency. */
public final class DesktopLinkService extends Service {
    static final String ACTION_UPDATE = "com.paneldeck.aida.DESKTOP_UPDATED";
    static final String KEY_ENABLED = "desktop_link_enabled", KEY_TOKEN = "desktop_pairing_token", KEY_URL = "desktop_lan_url", KEY_KEEPALIVE = "desktop_powered_keepalive";
    static final String WAITING_READING = "awaiting_first_hardware_reading";
    private static final String CHANNEL = "desktop_connection";
    private static volatile String latest, mode = "on", status = "等待连接";
    private static volatile long lastSeen, startedAt, localHoldUntil;
    private static volatile boolean requestHold;
    private static volatile DesktopLinkService instance;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private ExecutorService worker, packWorker;
    // A slow write never blocks reading the event stream. Only the newest unsent
    // request matters, and it reads current preferences when it actually runs.
    private static ExecutorService latestWorker(String name) {
        return new java.util.concurrent.ThreadPoolExecutor(1, 1, 0L, TimeUnit.MILLISECONDS,
                new java.util.concurrent.ArrayBlockingQueue<>(1), task -> new Thread(task, name),
                new java.util.concurrent.ThreadPoolExecutor.DiscardOldestPolicy());
    }
    private final ExecutorService themeWorker = latestWorker("panel-theme");
    private final ExecutorService statusWorker = latestWorker("panel-feedback");
    private volatile int initializingTheme = -1;
    // Guarded by PanelTheme.class. A PC that predates a built-in can reject
    // its ID. Keep it locally until the PC explicitly changes its selection.
    private int localOnlyGeneration = -1, peerThemeGeneration = -1;
    private String peerTheme;
    private long sampleTimestamp, sampleAge, sampleReceived;
    private volatile long packets, themeFailures, statusFailures;
    private final java.util.concurrent.atomic.AtomicBoolean packBusy = new java.util.concurrent.atomic.AtomicBoolean();
    private volatile boolean destroyed;
    private volatile HttpURLConnection activeConnection;
    private PowerManager.WakeLock networkWake;
    private volatile String appliedMode = "on";
    private volatile String acknowledgedMode;
    private static volatile boolean peerFeedback;
    private String appVersion = "";
    private long nextPowerRefresh, lastWakeAttempt;
    private final Semaphore retry = new Semaphore(0);
    private volatile int generation;
    private volatile boolean pairingInvalid;
    private volatile boolean retryTheme;
    private final java.util.concurrent.atomic.AtomicBoolean themeRequested = new java.util.concurrent.atomic.AtomicBoolean();
    private ConnectivityManager connectivity;
    private final ConnectivityManager.NetworkCallback networks = new ConnectivityManager.NetworkCallback() {
        @Override public void onAvailable(Network network) { interruptConnection(); }
        @Override public void onLost(Network network) { interruptConnection(); }
    };
    private synchronized void interruptConnection() {
        generation++;
        nextPackSync=0;
        retry.release();
        HttpURLConnection connection = activeConnection;
        if (connection != null) new Thread(connection::disconnect, "panel-disconnect").start();
    }

    static boolean enabled(Context c) { return ScheduleManager.prefs(c).getBoolean(KEY_ENABLED, false); }
    private static final class SavedLink {
        final boolean enabled;
        final String url, token;
        SavedLink(Context context) {
            // Pairing replaces all three values in one edit. A background probe
            // must never combine one computer's token with another one's URL.
            java.util.Map<String, ?> snapshot = ScheduleManager.prefs(context).getAll();
            enabled = Boolean.TRUE.equals(snapshot.get(KEY_ENABLED));
            url = snapshot.get(KEY_URL) instanceof String address ? address : "";
            token = snapshot.get(KEY_TOKEN) instanceof String secret ? secret : "";
        }
    }
    static boolean connected() { return lastSeen > 0 && SystemClock.elapsedRealtime() - lastSeen < 12000L; }
    static String json() { return connected() ? latest : null; }
    static String status() { return connected() ? "电脑已连接 · 局域网联动" : status; }
    enum Repair { PAIR, ADDRESS, RETRY, PERMISSION, NONE }
    static final class Diagnosis {
        final String detail;
        final Repair repair;
        Diagnosis(String detail, Repair repair) { this.detail = detail; this.repair = repair; }
    }
    // Only probe the saved, paired endpoint. Never send a token to an edited address.
    static Diagnosis diagnose(Context context) {
        SavedLink link = new SavedLink(context);
        if (!link.enabled || !link.token.matches("[a-fA-F0-9]{64}"))
            return new Diagnosis("还没有可用的配对。请在电脑的「连接与配对」生成二维码。", Repair.PAIR);
        DesktopLinkService service = instance;
        if (service == null) return new Diagnosis("后台连接未运行，可以重新启动。",Repair.RETRY);
        HttpURLConnection request = null;
        try {
            String base = LanAddress.normalize(link.url);
            request = connection(base + "/api/phone/snapshot" + service.batteryQuery(), link.token);
            int code = request.getResponseCode();
            if (code == 401) return new Diagnosis("已找到电脑，但配对已失效。请在电脑重新生成配对码。",Repair.PAIR);
            if (code != 200) return new Diagnosis("电脑返回 HTTP " + code + "，请核对服务端口和电脑版本。",Repair.ADDRESS);
            JSONObject json;
            try (InputStream in = request.getInputStream()) {
                json = new JSONObject(new String(ThemePacks.read(in, 128*1024),StandardCharsets.UTF_8));
            }
            if (json.optInt("protocolVersion") != 2) return new Diagnosis("电脑端协议不兼容，请更新电脑端。",Repair.NONE);
            if (!connected()) return new Diagnosis("地址和配对正常，实时连接未恢复。",Repair.RETRY);
            if (!freshReading(json)) return new Diagnosis("连接正常，硬件读数尚未更新。请在电脑「采集与运行」检查来源和授权。",Repair.NONE);
            if (!android.provider.Settings.canDrawOverlays(context))
                return new Diagnosis("硬件读数正常。后台唤醒缺少「显示在其他应用上层」权限。",Repair.PERMISSION);
            return new Diagnosis("地址、配对、实时连接和硬件读数正常。上次采样距今 "
                    + (json.optLong("sampleAgeMs") / 1000) + " 秒。",Repair.NONE);
        } catch (IllegalArgumentException e) {
            return new Diagnosis("已保存的地址无效，请核对电脑显示的局域网地址。",Repair.ADDRESS);
        } catch (java.net.ConnectException e) {
            return new Diagnosis("无法连接服务端口，请确认电脑端已启动并检查监听地址。",Repair.ADDRESS);
        } catch (org.json.JSONException e) {
            return new Diagnosis("返回内容无法识别，请确认地址指向曜屏电脑端。",Repair.ADDRESS);
        } catch (Exception e) {
            return new Diagnosis("电脑未响应。请检查电脑是否休眠、手机 Wi-Fi 和电脑是否在同一局域网。",Repair.RETRY);
        } finally { if (request != null) request.disconnect(); }
    }
    static String diagnostics(Context c) {
        String connection = status();
        if (!connected()) return connection;
        return connection + (peerFeedback ? " · 支持屏幕反馈" : " · 兼容电脑（无心跳反馈界面）")
                + "\n上次收到电脑策略 " + ("off".equals(mode) ? "息屏" : "亮屏")
                + " · " + ((SystemClock.elapsedRealtime() - lastSeen) / 1000) + " 秒前"
                + " · 系统" + (c.getSystemService(PowerManager.class).isInteractive() ? "亮屏" : "息屏");
    }
    static String screenMode() {
        return DesktopScreenPolicy.connectionMode(SystemClock.elapsedRealtime(), lastSeen, startedAt, localHoldUntil, mode);
    }
    static void hold() {
        localHoldUntil = SystemClock.elapsedRealtime() + 10 * 60000L; requestHold = true;
        DesktopLinkService s = instance;
        if (s != null) s.interruptConnection();
    }
    static void start(Context c) { c.startForegroundService(new Intent(c, DesktopLinkService.class)); }
    static String saveTheme(SharedPreferences prefs, String selected, String original) {
        synchronized (PanelTheme.class) {
            // Saving unrelated settings must not overwrite a theme changed on the PC.
            if (selected.equals(original)) return PanelTheme.normalize(prefs.getString(PanelTheme.KEY, "classic"));
            String theme = PanelTheme.normalize(selected);
            prefs.edit().putString(PanelTheme.KEY, theme).putString(PanelTheme.PENDING, theme).apply();
            return theme;
        }
    }
    static void requestThemeSync() {
        DesktopLinkService s = instance;
        if (s != null) s.themeRequested.set(true);
    }
    static void reconnect() {
        DesktopLinkService s = instance;
        if (s != null) s.resetConnection();
    }
    private synchronized void resetConnection() {
        startedAt = SystemClock.elapsedRealtime();
        latest = null; lastSeen = 0; status = "正在重新连接";
        localHoldUntil = 0; requestHold = false;
        pairingInvalid = false; acknowledgedMode = null; sampleTimestamp = 0;
        interruptConnection();
    }
    private synchronized void invalidatePairing(int attempt) {
        if (attempt == generation && !destroyed) {
            pairingInvalid = true;
            latest = null; lastSeen = 0;
            status = "配对已失效，请重新配对";
            interruptConnection();
        }
        throw new IllegalStateException("配对已失效，请重新配对");
    }

    @Override public void onCreate() {
        super.onCreate(); instance = this; latest = null; lastSeen = 0; mode = "on"; startedAt = SystemClock.elapsedRealtime();
        try { appVersion = getPackageManager().getPackageInfo(getPackageName(), 0).versionName; }
        catch (android.content.pm.PackageManager.NameNotFoundException ignored) { }
        NotificationManager manager = getSystemService(NotificationManager.class);
        manager.createNotificationChannel(new NotificationChannel(CHANNEL, "电脑连接", NotificationManager.IMPORTANCE_LOW));
        PendingIntent open = PendingIntent.getActivity(this, 9100, new Intent(this, MainActivity.class), PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
        startForeground(9100, new Notification.Builder(this, CHANNEL).setSmallIcon(R.drawable.ic_launcher)
                .setContentTitle("曜屏 · 电脑联动").setContentText("通过局域网接收硬件数据与电脑状态").setOngoing(true).setContentIntent(open).build());
        networkWake = ((PowerManager)getSystemService(POWER_SERVICE)).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "PanelDeck:lanConnection");
        networkWake.setReferenceCounted(false);
        connectivity = getSystemService(ConnectivityManager.class);
        connectivity.registerDefaultNetworkCallback(networks);
        packWorker = Executors.newSingleThreadExecutor();
        worker = Executors.newSingleThreadExecutor(); worker.execute(this::runConnection);
        handler.post(watchdog);
    }
    @Override public int onStartCommand(Intent intent, int flags, int startId) { return START_STICKY; }
    private final Runnable watchdog = new Runnable() {
        @Override public void run() {
            if (destroyed) return;
            applyMode(false);
            long now = SystemClock.elapsedRealtime();
            if (now >= nextPowerRefresh) {
                nextPowerRefresh = now + 15000L;
                WakePermissionMonitor.check(DesktopLinkService.this);
                sendBroadcast(new Intent(ACTION_UPDATE).setPackage(getPackageName()).putExtra("permissions", true));
                Intent battery = registerReceiver(null, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
                boolean plugged = battery != null && battery.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0;
                if (plugged && connected() && ScheduleManager.prefs(DesktopLinkService.this).getBoolean(KEY_KEEPALIVE, false)) {
                    if (networkWake.isHeld()) networkWake.release();
                    networkWake.acquire(20000L); // Optional compatibility mode, only while connected and powered.
                } else if (networkWake.isHeld()) networkWake.release();
            }
            handler.postDelayed(this, 1000L);
        }
    };
    private void applyMode(boolean hasData) {
        String proposed = screenMode();
        boolean changed = !proposed.equals(appliedMode);
        PowerManager power = (PowerManager)getSystemService(POWER_SERVICE);
        long now = SystemClock.elapsedRealtime();
        boolean locked = getSystemService(android.app.KeyguardManager.class).isKeyguardLocked();
        if (DesktopScreenPolicy.needsWake(connected(), proposed, power.isInteractive(), locked, MainActivity.panelResumed)
                && DesktopScreenPolicy.wakeAttemptDue(changed, now, lastWakeAttempt)) {
            lastWakeAttempt = now; ScreenWake.wake(this);
        }
        if ("off".equals(proposed) && !"off".equals(appliedMode)) {
            ScreenWake.release(); ScreenOffAdmin.lockIfEnabled(this);
        }
        appliedMode = proposed;
        if (changed || hasData) sendBroadcast(new Intent(ACTION_UPDATE).setPackage(getPackageName()));
    }
    private synchronized void accept(String raw, int expectedGeneration) throws Exception {
        JSONObject data = new JSONObject(raw), pc = data.getJSONObject("pc");
        if (data.optInt("protocolVersion", 0) != 2) throw new IllegalStateException("电脑端版本不兼容，请更新电脑端");
        // Older PC builds send neither field: they keep the original power-only behaviour.
        boolean displayOff = pc.optBoolean("displayOff", false);
        boolean followDisplay = "display".equals(pc.optString("screenFollow", "power"));
        String proposed = DesktopScreenPolicy.decide(pc.optBoolean("suspended", false), pc.optBoolean("manualOff", false), displayOff, followDisplay);
        data.getJSONObject("screen").put("mode", proposed);
        if (expectedGeneration != generation || destroyed) return;
        synchronized (PanelTheme.class) {
            SharedPreferences prefs = ScheduleManager.prefs(this);
            String theme = data.optString("panelTheme", "");
            if (PanelTheme.isKnown(theme)) {
                if (peerThemeGeneration == expectedGeneration && !theme.equals(peerTheme)) localOnlyGeneration = -1;
                peerTheme = theme;
                peerThemeGeneration = expectedGeneration;
                if (initializingTheme != expectedGeneration && localOnlyGeneration != expectedGeneration &&
                        !prefs.contains(PanelTheme.PENDING) && !theme.equals(prefs.getString(PanelTheme.KEY, "classic")))
                    prefs.edit().putString(PanelTheme.KEY, theme).apply();
            }
        }
        long now = SystemClock.elapsedRealtime(), timestamp = data.optLong("timestamp");
        long age = Math.max(0, data.optLong("sampleAgeMs", Long.MAX_VALUE));
        if (timestamp > 0 && timestamp == sampleTimestamp && sampleAge < Long.MAX_VALUE - (now - sampleReceived)) {
            age = Math.max(age, sampleAge + now - sampleReceived);
        }
        data.put("sampleAgeMs", age);
        sampleTimestamp = timestamp; sampleReceived = now; sampleAge = age; packets++;
        peerFeedback = data.optInt("feedbackVersion") >= 1;
        mode = proposed; latest = data.toString(); lastSeen = SystemClock.elapsedRealtime(); status = "电脑已连接";
        handler.post(() -> {
            if (expectedGeneration != generation || destroyed) return;
            applyMode(true);
            acknowledgedMode = proposed;
            SharedPreferences p = ScheduleManager.prefs(this);
            if (p.getBoolean(WAITING_READING, false) && freshReading(data)) {
                p.edit().remove(WAITING_READING).apply();
                sendBroadcast(new Intent(ACTION_UPDATE).setPackage(getPackageName()).putExtra("firstReading", true));
            }
        });
    }
    static boolean freshReading(JSONObject data) {
        long age = data.optLong("sampleAgeMs", Long.MAX_VALUE);
        if (data.optLong("timestamp") <= 0 || age < 0 || age > Math.max(20000, Math.min(122000, data.optLong("staleAfterMs", 20000)))) return false;
        JSONObject metrics = data.optJSONObject("metrics");
        if (metrics == null) return false;
        for (String key : new String[]{"cpuLoad","gpuLoad","ramUsed","cpuTemp","gpuTemp","ramLoad"}) {
            JSONObject metric = metrics.optJSONObject(key);
            if (metric != null && metric.opt("value") instanceof Number) return true;
        }
        return false;
    }
    private int displayState() {
        android.view.Display display = getSystemService(android.hardware.display.DisplayManager.class)
                .getDisplay(android.view.Display.DEFAULT_DISPLAY);
        return display == null ? android.view.Display.STATE_UNKNOWN : display.getState();
    }
    private String batteryQuery() {
        Intent battery = registerReceiver(null, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        int level = battery == null ? 0 : battery.getIntExtra(BatteryManager.EXTRA_LEVEL, 0) * 100 / Math.max(1, battery.getIntExtra(BatteryManager.EXTRA_SCALE, 100));
        boolean plugged = battery != null && battery.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0;
        String ack = acknowledgedMode;
        return "?battery=" + level + "&charging=" + (plugged ? 1 : 0) + "&feedback=1&version=" + android.net.Uri.encode(appVersion)
                + "&display=" + displayState()
                + "&interactive=" + (getSystemService(PowerManager.class).isInteractive() ? 1 : 0)
                + "&visible=" + (MainActivity.panelVisible ? 1 : 0)
                + "&wake=" + (android.provider.Settings.canDrawOverlays(this) ? 1 : 0)
                + (connected() && ack != null ? "&ack=" + ack : "");
    }
    private void runConnection() {
        int failures = 0;
        while (!destroyed) {
            int attempt = generation;
            long opened = SystemClock.elapsedRealtime();
            try {
                SavedLink link = new SavedLink(this);
                if (!link.enabled) { stopSelf(); return; }
                if (pairingInvalid) { retry.tryAcquire(30, TimeUnit.SECONDS); continue; }
                String base = LanAddress.normalize(link.url);
                String token = link.token;
                if (!token.matches("[a-fA-F0-9]{64}")) invalidatePairing(attempt);
                syncPacksSafely(base, token, attempt);
                initializingTheme = attempt;
                queueTheme(base, token, attempt);
                if (attempt != generation || destroyed) continue;
                HttpURLConnection connection = connection(base + "/api/phone/events" + batteryQuery(), token);
                activeConnection = connection; connection.setReadTimeout(15000);
                try {
                    int code = connection.getResponseCode();
                    if (code == 401) invalidatePairing(attempt);
                    if (code != 200) throw new java.io.IOException("Unavailable");
                    String type = connection.getContentType();
                    if (type == null || !type.startsWith("text/event-stream")) throw new java.io.IOException("Invalid stream");
                    long nextStatus = 0;
                    int previousFlags = -1;
                    try (InputStream in = new java.io.BufferedInputStream(connection.getInputStream())) {
                        while (!destroyed && attempt == generation) {
                            String event = EventStream.readEvent(in);
                            accept(event, attempt);
                            if (attempt != generation || destroyed) break;
                            boolean syncNow = themeRequested.getAndSet(false);
                            long now = SystemClock.elapsedRealtime();
                            if (now - opened > 10000) failures = 0;
                            String ack = acknowledgedMode;
                            int flags = (MainActivity.panelVisible ? 1 : 0) | ("off".equals(ack) ? 2 : 0)
                                    | (getSystemService(PowerManager.class).isInteractive() ? 4 : 0)
                                    | (ack != null ? 8 : 0) | (displayState() << 4);
                            if (now >= nextStatus || flags != previousFlags) {
                                queueFeedback(base, token, attempt);
                                previousFlags = flags;
                                syncPacksSafely(base, token, attempt);
                                syncNow |= retryTheme;
                                nextStatus = now + 10000;
                            }
                            if (syncNow) queueTheme(base, token, attempt);
                        }
                    }
                } finally { connection.disconnect(); if (activeConnection == connection) activeConnection = null; }
            } catch (InterruptedException e) { return; }
            catch (Exception e) {
                if (attempt != generation || destroyed) continue;
                failures = Math.min(5, failures + 1);
                status = e instanceof IllegalArgumentException || e instanceof IllegalStateException ? e.getMessage() : "连接中断，正在重连";
                android.util.Log.w("PanelDeckLink", "Connection retry: " + e.getClass().getSimpleName());
            }
            if (!destroyed) {
                try {
                    if (attempt == generation) retry.tryAcquire(EventStream.retryDelay(failures), TimeUnit.MILLISECONDS);
                    retry.drainPermits();
                } catch (InterruptedException e) { return; }
            }
        }
    }
    private void queueFeedback(String base, String token, int attempt) {
        statusWorker.execute(() -> {
            if (destroyed || attempt != generation) return;
            try {
                long hold = localHoldUntil;
                if (requestHold) {
                    if (SystemClock.elapsedRealtime() < hold) request(base + "/api/phone/hold", token, null);
                    if (attempt == generation && hold == localHoldUntil) requestHold = false;
                }
                if (!destroyed && attempt == generation) request(base + "/api/phone/status" + batteryQuery(), token, null);
            } catch (Exception ignored) { statusFailures++; }
        });
    }
    private volatile long nextPackSync;
    private void syncPacksSafely(String base, String token, int expectedGeneration) {
        long now = SystemClock.elapsedRealtime();
        if (now < nextPackSync || !packBusy.compareAndSet(false, true)) return;
        nextPackSync = now + 30000;
        try {
            packWorker.execute(() -> {
                try {
                    if (ThemePacks.syncIfNeeded(this, base, token) && expectedGeneration == generation && !destroyed) {
                        retryTheme = true;
                        sendBroadcast(new Intent(ACTION_UPDATE).setPackage(getPackageName()));
                    }
                } catch (Exception e) {
                    android.util.Log.w("PanelDeckLink", "Theme packs deferred: " + e.getClass().getSimpleName());
                } finally {
                    packBusy.set(false);
                }
            });
        } catch (java.util.concurrent.RejectedExecutionException e) { packBusy.set(false); }
    }
    private void queueTheme(String base, String token, int attempt) {
        themeWorker.execute(() -> {
            if (destroyed || attempt != generation) return;
            try {
                syncTheme(base, token, attempt);
                if (attempt == generation) retryTheme = false;
            } catch (Exception error) {
                if (!destroyed && attempt == generation) { themeFailures++; retryTheme = true; }
            } finally { if (initializingTheme == attempt) initializingTheme = -1; }
        });
    }
    private void syncTheme(String base, String token, int expectedGeneration) throws Exception {
        SharedPreferences prefs = ScheduleManager.prefs(this);
        String pending, selected;
        synchronized (PanelTheme.class) {
            pending = prefs.getString(PanelTheme.PENDING, "");
            selected = PanelTheme.normalize(pending.isEmpty() ? prefs.getString(PanelTheme.KEY, "classic") : pending);
        }
        HttpURLConnection c = connection(base + "/api/phone/theme", token);
        c.setRequestMethod("POST"); c.setDoOutput(true); c.setRequestProperty("Content-Type", "application/json");
        try {
            byte[] body = new JSONObject().put("theme", selected).put("initialize", pending.isEmpty()).toString().getBytes(StandardCharsets.UTF_8);
            try (java.io.OutputStream out = c.getOutputStream()) { out.write(body); }
            int code = c.getResponseCode();
            if (code == 404) return; // Old PC versions retain local-only theme selection.
            if (code == 400) {
                // Unsupported ID, e.g. cobalt on a 2.11 desktop. This is a
                // permanent rejection, not a failed delivery worth retrying.
                synchronized (PanelTheme.class) {
                    if (destroyed || expectedGeneration != generation ||
                            !pending.equals(prefs.getString(PanelTheme.PENDING, "")) ||
                            !selected.equals(prefs.getString(PanelTheme.KEY, "classic"))) return;
                    localOnlyGeneration = expectedGeneration;
                    if (!pending.isEmpty()) prefs.edit().remove(PanelTheme.PENDING).apply();
                }
                return;
            }
            if (code == 401) invalidatePairing(expectedGeneration);
            if (code != 200) throw new java.io.IOException("Theme sync unavailable");
            try (InputStream in = c.getInputStream()) {
                byte[] bytes = new byte[1025]; int count = 0, n;
                while (count < bytes.length && (n = in.read(bytes, count, bytes.length - count)) != -1) count += n;
                if (count > 1024) throw new java.io.IOException("Invalid theme response");
                String theme = new JSONObject(new String(bytes, 0, count, StandardCharsets.UTF_8)).optString("theme", "");
                if (!PanelTheme.isKnown(theme)) throw new java.io.IOException("Unknown theme");
                synchronized (PanelTheme.class) {
                    if (destroyed || expectedGeneration != generation || !pending.equals(prefs.getString(PanelTheme.PENDING, ""))) return;
                    localOnlyGeneration = -1;
                    prefs.edit().putString(PanelTheme.KEY, theme).remove(PanelTheme.PENDING).apply();
                    sendBroadcast(new Intent(ACTION_UPDATE).setPackage(getPackageName()));
                }
            }
        } finally { c.disconnect(); }
    }
    private static HttpURLConnection connection(String url, String token) throws Exception {
        HttpURLConnection c = (HttpURLConnection)new URL(url).openConnection();
        c.setConnectTimeout(3000); c.setReadTimeout(4000); c.setInstanceFollowRedirects(false);
        if (token != null) c.setRequestProperty("Authorization", "Bearer " + token);
        return c;
    }
    static String request(String url, String token, String body) throws Exception {
        HttpURLConnection c = connection(url, token);
        c.setRequestMethod("POST");
        try {
            if (body != null) {
                c.setDoOutput(true); c.setRequestProperty("Content-Type", "application/json");
                try (java.io.OutputStream out = c.getOutputStream()) { out.write(body.getBytes(StandardCharsets.UTF_8)); }
            }
            int statusCode = c.getResponseCode();
            if (statusCode != 200) {
                if (url.endsWith("/api/pair") && statusCode == 401) throw new IllegalStateException("配对码错误、已使用或已过期，请在电脑重新生成");
                throw new java.io.IOException("电脑返回 HTTP " + statusCode);
            }
            try (InputStream in = c.getInputStream(); ByteArrayOutputStream out = new ByteArrayOutputStream()) {
                byte[] buffer = new byte[4096]; int n;
                while ((n = in.read(buffer)) != -1) { if (out.size() + n > 128 * 1024) throw new IllegalStateException("数据异常"); out.write(buffer, 0, n); }
                return out.toString("UTF-8");
            }
        } finally { c.disconnect(); }
    }
    @Override public void onDestroy() {
        destroyed = true; instance = null; handler.removeCallbacksAndMessages(null);
        interruptConnection();
        statusWorker.shutdownNow();
        themeWorker.shutdownNow();
        if (worker != null) worker.shutdownNow();
        if (packWorker != null) packWorker.shutdownNow();
        if (connectivity != null) connectivity.unregisterNetworkCallback(networks);
        if (networkWake != null && networkWake.isHeld()) networkWake.release();
        ScreenWake.release(); latest = null; lastSeen = 0; startedAt = 0;
        super.onDestroy();
    }
    @Override public IBinder onBind(Intent intent) { return null; }
    @Override protected void dump(java.io.FileDescriptor fd, java.io.PrintWriter writer, String[] args) {
        int current = getSystemService(BatteryManager.class).getIntProperty(BatteryManager.BATTERY_PROPERTY_CURRENT_NOW);
        if (current != Integer.MIN_VALUE && current != 0) writer.println("currentMicroAmp=" + current);
        writer.println("packets=" + packets + " themeFailures=" + themeFailures + " statusFailures=" + statusFailures);
        writer.println("connected=" + connected() + " mode=" + screenMode() + " status=" + status);
        writer.println("lastPacketAgeMs=" + (lastSeen == 0 ? -1 : SystemClock.elapsedRealtime() - lastSeen) + " generation=" + generation);
        writer.println("poweredKeepaliveHeld=" + (networkWake != null && networkWake.isHeld()));
        writer.println("backgroundLaunchPermission=" + android.provider.Settings.canDrawOverlays(this)
                + " panelResumed=" + MainActivity.panelResumed + " panelVisible=" + MainActivity.panelVisible
                + " lastWakeAttempt=" + lastWakeAttempt);
    }
}
