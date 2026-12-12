package com.paneldeck.aida;

import android.app.*;
import android.content.*;
import android.os.*;
import android.webkit.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.*;
import org.json.*;

/** Isolated loopback fixture; no production PC or physical device is contacted. */
public final class ThemePackInstrumentation extends Instrumentation {
  private volatile boolean running = true, deleted = false, broken = false, oldPc = false, slow = false;
  private final CountDownLatch slowEntered = new CountDownLatch(1);
  private ServerSocket server;
  private final String version = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
      token = UUID.randomUUID().toString().replace("-", "") + UUID.randomUUID().toString().replace("-", "");
  private int checks;
  private volatile boolean revision;
  private volatile int bulk;
  private volatile String catalogOverride;
  private final AtomicInteger cobaltRequests = new AtomicInteger();
  private final AtomicInteger downloaded = new AtomicInteger();
  private final AtomicInteger requests304 = new AtomicInteger(), artRequests = new AtomicInteger();
  private static String hash(String value) throws Exception {
    byte[] digest = java.security.MessageDigest.getInstance("SHA-256").digest(value.getBytes(StandardCharsets.UTF_8));
    return String.format(Locale.ROOT, "%064x", new java.math.BigInteger(1,digest));
  }

  @Override
  public void onCreate(Bundle b) {
    super.onCreate(b);
    start();
  }

  void check(boolean b, String s) {
    if (!b) throw new AssertionError(s);
    checks++;
  }

  void serve() {
    while (running)
      try {
        Socket s = server.accept();
        new Thread(
                () -> {
                  try (Socket c = s) {
                    c.setSoTimeout(3000);
                    BufferedReader in =
                        new BufferedReader(
                            new InputStreamReader(c.getInputStream(), StandardCharsets.UTF_8));
                    String line = in.readLine(), x;
                    boolean auth = false, conditional = false;
                    while ((x = in.readLine()) != null && !x.isEmpty()) {
                      if (x.equalsIgnoreCase("Authorization: Bearer " + token)) auth = true;
                      if (x.equalsIgnoreCase("If-None-Match: \"" + version + "\"")) conditional = true;
                    }
                    String path = line.split(" ")[1], body = "", type = "text/plain";
                    int status = 200;
                    if (!auth) status = 401;
                    else if (path.equals("/api/themes")) {
                      if (oldPc) status = 404;
                      if (slow) { slowEntered.countDown(); Thread.sleep(2000); }
                      body =
                          deleted
                              ? "[]"
                              : "[{\"id\":\"sample-pack\",\"name\":\"Sample\",\"description\":\"test\",\"landscape\":true,\"assets\":[\"art.webp\"],\"version\":\""
                                  + (broken ? version.replace('a', 'b') : version)
                                  + "\"}]";
                      type = "application/json";
                      if (catalogOverride != null) {
                        body = catalogOverride;
                      } else if (conditional && !revision && (!deleted || bulk > 0) && !broken) {
                        requests304.incrementAndGet(); status = 304; body = "";
                      } else if (bulk > 0) {
                        JSONArray array = new JSONArray();
                        for (int i=0; i<bulk; i++) array.put(new JSONObject()
                            .put("name","Batch " + i).put("id","batch-"+i).put("version",version)
                            .put("assets",new JSONArray()).put("digests",new JSONObject().put("theme.css",hash("/* test */"))));
                        body = array.toString();
                      } else if (revision) {
                        JSONObject pack = new JSONArray(body).getJSONObject(0);
                        pack.put("version",version.replace('a','c'));
                        pack.put("digests",new JSONObject().put("theme.css",hash("/* changed */")).put("art.webp",hash("asset")));
                        body = new JSONArray().put(pack).toString();
                      }
                    } else if (path.startsWith("/theme-packs/cobalt/")) {
                      cobaltRequests.incrementAndGet();
                      status = 404;
                    } else if (path.startsWith("/theme-packs/batch-")) {
                      downloaded.incrementAndGet(); body = "/* test */";
                    } else if (path.startsWith("/theme-packs/sample-pack/theme.css")) {
                      body = "body[data-theme=sample-pack]{background-color:rgb(1, 2, 3)}";
                      if (revision) body = "/* changed */";
                      type = "text/css";
                    } else if (path.startsWith("/theme-packs/sample-pack/art.webp")) {
                      artRequests.incrementAndGet();
                      if (broken) status = 404;
                      else body = "asset";
                    } else status = 404;
                    byte[] bytes = body.getBytes(StandardCharsets.UTF_8);
                    OutputStream out = c.getOutputStream();
                    out.write(
                        ("HTTP/1.1 "
                                + status
                                + " OK\r\nContent-Type: "
                                + type
                                + "\r\nETag: \"" + (revision ? version.replace('a','c') : version) + "\"\r\nContent-Length: "
                                + bytes.length
                                + "\r\nConnection: close\r\n\r\n")
                            .getBytes(StandardCharsets.US_ASCII));
                    out.write(bytes);
                    out.flush();
                  } catch (Exception ignored) {
                  }
                })
            .start();
      } catch (IOException e) {
        if (running) throw new RuntimeException(e);
      }
  }

  private void checkCobaltUpgrade(Context c, String base, File root, File manifest) throws Exception {
    check(PanelTheme.isBuiltin("cobalt"), "cobalt must be bundled before testing migration");
    JSONObject retired = new JSONObject().put("id", "cobalt").put("name", "Old custom")
        .put("version", version).put("assets", new JSONArray());
    JSONObject sample = new JSONObject().put("id", "sample-pack").put("name", "Sample")
        .put("version", version).put("assets", new JSONArray().put("art.webp"));
    String mixed = new JSONArray().put(retired)
        .put(new JSONObject(retired.toString()).put("id", "petal"))
        .put(new JSONObject(retired.toString()).put("id", "opal"))
        .put(sample).toString();
    String href = ThemePacks.ORIGIN + "cobalt/" + version + "/theme.css";
    ScheduleManager.prefs(c).edit().putString(PanelTheme.KEY, "cobalt").commit();
    try {
      catalogOverride = mixed;
      int images = artRequests.get();
      check(ThemePacks.sync(c, base, token) && artRequests.get() == images + 1,
          "cold sync from old PC downloads non-conflicting pack");
      String expected = new JSONArray().put(sample).toString();
      check(expected.equals(new String(ThemePacks.readFile(manifest, 4096), StandardCharsets.UTF_8)),
          "only eligible entries committed");

      // Simulate an upgrade with an already complete custom cobalt in the old cache.
      File dir = new File(new File(root, "cobalt"), version);
      check(dir.mkdirs(), "no reserved directory created by download");
      File css = new File(dir, "theme.css");
      byte[] original = "/* original custom theme */".getBytes(StandardCharsets.UTF_8);
      try (FileOutputStream out = new FileOutputStream(css)) { out.write(original); }
      try (FileOutputStream out = new FileOutputStream(manifest)) {
        out.write(mixed.getBytes(StandardCharsets.UTF_8));
      }
      ThemePacks.load(c, base, token);
      JSONArray visible = ThemePacks.descriptors();
      check(visible.length() == 1 && visible.getJSONObject(0).getString("id").equals("sample-pack")
              && PanelTheme.isKnown("sample-pack") && ThemePacks.response(href) == null,
          "offline migration keeps unrelated packs, hides reserved CSS");
      check(Collections.frequency(Arrays.asList(PanelTheme.snapshot()[0]), "cobalt") == 1,
          "reserved ID appears once");

      // Even ignored entries count towards limits and must pass all validation before filtering.
      JSONArray oversized = new JSONArray().put(retired);
      for (int i = 0; i < 64; i++)
        oversized.put(new JSONObject(sample.toString()).put("id", "extra-" + i));
      JSONArray[] invalid = {
          new JSONArray().put(sample).put(sample),
          new JSONArray().put(retired).put(retired),
          new JSONArray().put(new JSONObject(retired.toString()).put("id", "studio")),
          new JSONArray().put(new JSONObject(retired.toString()).put("name", JSONObject.NULL)),
          new JSONArray().put(new JSONObject(retired.toString()).put("version", "../outside")),
          new JSONArray().put(new JSONObject(retired.toString()).put("assets", new JSONArray().put("../art.webp"))),
          new JSONArray().put(new JSONObject(retired.toString()).put("assets", new JSONArray().put("a.png").put("A.PNG"))),
          new JSONArray().put(new JSONObject(retired.toString()).put("digests", new JSONObject().put("theme.css", "bad"))),
          oversized
      };
      for (int i = 0; i < invalid.length; i++) {
        // Check the validator directly too, so a later HTTP 404 cannot mask accidental acceptance.
        boolean invalidOffline = false;
        try { ThemePacks.validateAvailable(root, invalid[i]); }
        catch (IOException | JSONException expectedError) { invalidOffline = true; }
        check(invalidOffline, "invalid offline catalog rejected: " + i);
        catalogOverride = invalid[i].toString();
        boolean rejected = false;
        try { ThemePacks.sync(c, base, token); }
        catch (IOException | JSONException expectedError) { rejected = true; }
        check(rejected && visible.toString().equals(ThemePacks.descriptors().toString())
                && mixed.equals(new String(ThemePacks.readFile(manifest, 4096), StandardCharsets.UTF_8)),
            "invalid catalog rejected without replacing cache: " + i);
      }
      catalogOverride = mixed;
      check(!ThemePacks.sync(c, base, token)
              && expected.equals(new String(ThemePacks.readFile(manifest, 4096), StandardCharsets.UTF_8)),
          "old desktop resync migrates manifest without changing the active catalog");
      check(cobaltRequests.get() == 0 && Arrays.equals(original, ThemePacks.readFile(css, 4096))
              && ThemePacks.response(href) == null
              && "cobalt".equals(ScheduleManager.prefs(c).getString(PanelTheme.KEY, "")),
          "reserved CSS never downloaded, deleted, served or selected over builtin");
    } finally {
      catalogOverride = null;
    }
  }

  @Override
  public void onStart() {
    Bundle result = new Bundle();
    int status = Activity.RESULT_CANCELED;
    Context c = getTargetContext();
    android.content.SharedPreferences p = ScheduleManager.prefs(c);
    String prevUrl = p.getString(DesktopLinkService.KEY_URL, ""),
        prevToken = p.getString(DesktopLinkService.KEY_TOKEN, ""),
        prevTheme = p.getString(PanelTheme.KEY, "classic"),
        prevPending = p.getString(PanelTheme.PENDING, null);
    try {
      server = new ServerSocket(0, 5, InetAddress.getByName("127.0.0.1"));
      new Thread(this::serve).start();
      String base = "http://127.0.0.1:" + server.getLocalPort();
      p.edit()
          .putString(DesktopLinkService.KEY_URL, base)
          .putString(DesktopLinkService.KEY_TOKEN, token)
          .commit();
      ThemePacks.load(c, base, token);
      check(ThemePacks.sync(c, base, token), "download catalog");
      check(PanelTheme.isKnown("sample-pack"), "registered");
      String href = ThemePacks.descriptors().getJSONObject(0).getString("stylesheet");
      check(ThemePacks.response(href) != null, "cached stylesheet");
      check(ThemePacks.response(href.replace("theme.css", "art.webp")) != null, "relative asset");
      check(
          ThemePacks.response(href.replace("theme.css", "../secret")) == null,
          "traversal rejected");
      ThemePacks.load(c, base, token);
      check(PanelTheme.isKnown("sample-pack"), "offline cache reload");
      File cacheRoot = new File(new File(c.getFilesDir(), "theme-packs"), ThemePacks.identity(base, token));
      File manifest = new File(cacheRoot, "manifest.json");
      long modified = manifest.lastModified();
      check(!ThemePacks.sync(c, base, token) && manifest.lastModified() == modified, "unchanged catalog does not rewrite manifest");
      check(!ThemePacks.syncIfNeeded(c,base,token) && requests304.get()==1, "validated unchanged catalog uses HTTP 304");
      slow = true;
      Thread slowSync = new Thread(() -> { try { ThemePacks.sync(c, base, token); } catch (Exception ignored) {} });
      slowSync.start();
      check(slowEntered.await(3, TimeUnit.SECONDS), "slow request started");
      long begin = SystemClock.elapsedRealtime();
      check(ThemePacks.response(href) != null && SystemClock.elapsedRealtime() - begin < 500, "cache access does not wait for network");
      slowSync.join(4000); slow = false;
      CountDownLatch loaded = new CountDownLatch(1);
      AtomicReference<WebView> ref = new AtomicReference<>();
      runOnMainSync(
          () -> {
            WebView w = new WebView(c);
            ref.set(w);
            w.getSettings().setJavaScriptEnabled(true);
            w.getSettings().setAllowFileAccess(false);
            w.setWebViewClient(
                new WebViewClient() {
                  @Override
                  public WebResourceResponse shouldInterceptRequest(
                      WebView v, WebResourceRequest r) {
                    return ThemePacks.response(r.getUrl().toString());
                  }

                  @Override
                  public void onPageFinished(WebView v, String u) {
                    loaded.countDown();
                  }
                });
            w.loadUrl(PanelTheme.LOCAL_URL);
          });
      check(loaded.await(15, TimeUnit.SECONDS), "page loaded");
      CountDownLatch applied = new CountDownLatch(1);
      AtomicReference<String> color = new AtomicReference<>();
      runOnMainSync(
          () ->
              ref.get()
                  .evaluateJavascript(
                      "PanelDeck.setThemePacks("
                          + ThemePacks.descriptors()
                          + ");PanelDeck.setTheme('sample-pack');setTimeout(()=>{},0)",
                      null));
      Thread.sleep(1200);
      runOnMainSync(
          () ->
              ref.get()
                  .evaluateJavascript(
                      "getComputedStyle(document.body).backgroundColor",
                      v -> {
                        color.set(v);
                        applied.countDown();
                      }));
      check(
          applied.await(5, TimeUnit.SECONDS) && "\"rgb(1, 2, 3)\"".equals(color.get()),
          "WebView applied downloaded CSS: " + color.get());
      runOnMainSync(() -> ref.get().destroy());
      oldPc = true;
      check(!ThemePacks.sync(c, base, token) && PanelTheme.isKnown("sample-pack"), "old PC keeps cache");
      oldPc = false;
      broken = true;
      boolean rejected = false;
      try { ThemePacks.sync(c, base, token); } catch (IOException expected) { rejected = true; }
      check(rejected && href.equals(ThemePacks.descriptors().getJSONObject(0).getString("stylesheet")), "incomplete update keeps previous version");
      check(!new File(new File(cacheRoot, "sample-pack"), version.replace('a','b')).exists(), "failed version cleaned");
      broken = false;
      int images = artRequests.get();
      revision = true;
      check(ThemePacks.syncIfNeeded(c,base,token) && artRequests.get()==images, "CSS-only revision reuses previous image");
      File art = new File(new File(new File(cacheRoot,"sample-pack"),version.replace('a','c')),"art.webp");
      try (FileOutputStream damaged = new FileOutputStream(art)) { damaged.write(0); }
      check(ThemePacks.sync(c,base,token) && artRequests.get()==images+1 && art.length()==5, "repair damaged cached image");
      revision = false;
      p.edit().putString(PanelTheme.KEY, "sample-pack").commit();
      deleted = true;
      check(ThemePacks.sync(c, base, token), "deletion sync");
      check(
          !PanelTheme.isKnown("sample-pack") && "classic".equals(p.getString(PanelTheme.KEY, "")),
          "deleted pack fallback");
      checkCobaltUpgrade(c, base, cacheRoot, manifest);
      StringBuilder timing = new StringBuilder();
      for (int size : new int[]{1,15,64}) {
        bulk = size;
        long cold = SystemClock.elapsedRealtime();
        check(ThemePacks.sync(c,base,token) && downloaded.get()==size, "only missing packs downloaded");
        long warm = SystemClock.elapsedRealtime();
        check(!ThemePacks.syncIfNeeded(c,base,token) && downloaded.get()==size,"cached bulk catalog unchanged");
        long done = SystemClock.elapsedRealtime();
        File css = new File(new File(new File(cacheRoot,"batch-0"),version),"theme.css");
        check(css.delete() && ThemePacks.sync(c,base,token) && css.isFile() && downloaded.get()==size+1, "single missing file recovery");
        downloaded.decrementAndGet();
        timing.append("catalog ").append(size).append(" growMs=").append(warm-cold)
            .append(" cachedMs=").append(done-warm).append(" repairMs=").append(SystemClock.elapsedRealtime()-done).append("\n");
      }
      ThemePacks.load(c, base, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
      check(!PanelTheme.isKnown("sample-pack"), "PC identity isolation");
      result.putString(
          "stream", "PASS " + checks + " theme-pack tests including real WebView CSS\n" + timing);
      status = Activity.RESULT_OK;
    } catch (Throwable e) {
      result.putString("stream", "FAIL " + android.util.Log.getStackTraceString(e));
    } finally {
      running = false;
      try {
        if (server != null) server.close();
      } catch (Exception ignored) {
      }
      p.edit()
          .putString(DesktopLinkService.KEY_URL, prevUrl)
          .putString(DesktopLinkService.KEY_TOKEN, prevToken)
          .putString(PanelTheme.KEY, prevTheme)
          .putString(PanelTheme.PENDING, prevPending)
          .commit();
      ThemePacks.load(c, prevUrl, prevToken);
    }
    finish(status, result);
  }
}
