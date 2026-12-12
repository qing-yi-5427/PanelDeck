package com.paneldeck.aida;

import android.content.Context;
import android.webkit.WebResourceResponse;
import java.io.*;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.*;
import org.json.JSONArray;
import org.json.JSONObject;

/** Downloaded appearance is isolated by paired PC and committed only when complete. */
final class ThemePacks {
  static final String ORIGIN = "https://paneldeck.local/theme-packs/";
  private static final int MAX_CATALOG = 512 * 1024,
      MAX_CSS = 1024 * 1024,
      MAX_ASSET = 12 * 1024 * 1024,
      MAX_TOTAL = 96 * 1024 * 1024;

  private static final class Snapshot {
    final File root;
    final JSONArray packs;

    Snapshot(File root, JSONArray packs) {
      this.root = root;
      this.packs = packs;
    }
  }

  private static volatile Snapshot snapshot = new Snapshot(null, new JSONArray());
  private static final String ID = "[a-z][a-z0-9-]{0,39}", VERSION = "[a-f0-9]{64}";
  private static final String ASSET =
      "(?i)[a-z0-9][a-z0-9_-]{0,63}\\.(png|jpg|jpeg|webp|gif|avif|woff|woff2)";

  private ThemePacks() {}

  static String identity(String base, String token) throws Exception {
    byte[] digest =
        MessageDigest.getInstance("SHA-256")
            .digest((base + "\n" + token).getBytes(StandardCharsets.UTF_8));
    StringBuilder s = new StringBuilder();
    for (byte b : digest) s.append(String.format(java.util.Locale.ROOT, "%02x", b & 255));
    return s.toString();
  }

  static void load(Context c, String base, String token) {
    try {
      File root = new File(new File(c.getFilesDir(), "theme-packs"), identity(base, token));
      File manifest = new File(root, "manifest.json");
      JSONArray packs =
          manifest.isFile()
              ? new JSONArray(new String(readFile(manifest, MAX_CATALOG), StandardCharsets.UTF_8))
              : new JSONArray();
      JSONArray available = validateAvailable(root, packs);
      snapshot = new Snapshot(root, available);
      publishThemes(available);
    } catch (Exception e) {
      snapshot = new Snapshot(null, new JSONArray());
      publishThemes(snapshot.packs);
    }
  }

  private static void publishThemes(JSONArray packs) {
    String[] ids = new String[packs.length()], names = new String[packs.length()], descriptions = new String[packs.length()];
    for (int i=0; i<packs.length(); i++) {
      JSONObject p = packs.optJSONObject(i);
      ids[i] = p.optString("id"); names[i] = p.optString("name"); descriptions[i] = p.optString("description");
    }
    PanelTheme.setPacks(ids, names, descriptions);
  }

  private static String stringField(JSONObject object, String key) throws Exception {
    // Android's getString also converts JSON null, numbers and nested objects to text.
    Object value = object.get(key);
    if (!(value instanceof String)) throw new IOException("Invalid pack field");
    return (String) value;
  }

  /** Validate the whole wire catalog before touching any files, including entries we skip. */
  private static JSONArray validateCatalog(JSONArray packs) throws Exception {
    JSONArray ok = new JSONArray();
    if (packs.length() > 64) throw new IOException("Too many packs");
    HashSet<String> seen = new HashSet<>();
    for (int i = 0; i < packs.length(); i++) {
      JSONObject p = packs.getJSONObject(i);
      String id = stringField(p, "id"), ver = stringField(p, "version");
      if (!id.matches(ID) || !ver.matches(VERSION) || !seen.add(id))
        throw new IOException("Invalid pack");
      String name = stringField(p, "name");
      String desc = p.has("description") ? stringField(p, "description") : "";
      if (name.trim().isEmpty() || name.length() > 100 || desc.length() > 500
          || (p.has("landscape") && !(p.get("landscape") instanceof Boolean)))
        throw new IOException("Invalid description");
      JSONArray assets = p.getJSONArray("assets");
      if (assets.length() > 24) throw new IOException("Too many assets");
      JSONObject digests = p.has("digests") ? p.getJSONObject("digests") : null;
      if (digests != null && (digests.length() != assets.length() + 1
          || !stringField(digests, "theme.css").matches(VERSION)))
        throw new IOException("Invalid file digest");
      HashSet<String> files = new HashSet<>();
      for (int j = 0; j < assets.length(); j++) {
        String f = assets.getString(j);
        if (!f.matches(ASSET) || !files.add(f.toLowerCase(Locale.ROOT)))
          throw new IOException("Invalid asset");
        if (digests != null && !stringField(digests, f).matches(VERSION))
          throw new IOException("Invalid file digest");
      }
      // A pre-2.12 PC or cache may contain custom packs with the three new IDs.
      // Only those validated entries are superseded by the new built-ins.
      if (PanelTheme.isBuiltin(id)) {
        if (id.equals("cobalt") || id.equals("petal") || id.equals("opal")) continue;
        throw new IOException("Reserved pack ID");
      }
      ok.put(p);
    }
    return ok;
  }

  static JSONArray validateAvailable(File root, JSONArray packs) throws Exception {
    JSONArray valid = validateCatalog(packs), ok = new JSONArray();
    for (int i = 0; i < valid.length(); i++) {
      JSONObject p = valid.getJSONObject(i);
      File dir = new File(new File(root, p.getString("id")), p.getString("version"));
      boolean exists = new File(dir, "theme.css").isFile();
      JSONArray assets = p.getJSONArray("assets");
      for (int j = 0; exists && j < assets.length(); j++)
        exists = new File(dir, assets.getString(j)).isFile();
      if (exists) ok.put(p);
    }
    return ok;
  }

  static byte[] readFile(File f, int max) throws IOException {
    try (InputStream in = new FileInputStream(f)) {
      return read(in, max);
    }
  }

  static byte[] read(InputStream in, int max) throws IOException {
    ByteArrayOutputStream out = new ByteArrayOutputStream();
    byte[] b = new byte[8192];
    int n;
    while ((n = in.read(b)) != -1) {
      if (out.size() + n > max) throw new IOException("Too large");
      out.write(b, 0, n);
    }
    return out.toByteArray();
  }

  static byte[] fetch(String url, String token, int max) throws Exception {
    HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
    c.setConnectTimeout(3000);
    c.setReadTimeout(5000);
    c.setInstanceFollowRedirects(false);
    c.setRequestProperty("Authorization", "Bearer " + token);
    try {
      int code = c.getResponseCode();
      if (code == 404) throw new FileNotFoundException();
      if (code != 200) throw new IOException("HTTP " + code);
      try (InputStream in = c.getInputStream()) {
        return read(in, max);
      }
    } finally {
      c.disconnect();
    }
  }

  private static String validatedPc, catalogTag;
  private static long nextInspection;

  private static String digest(byte[] bytes) throws Exception {
    return hex(MessageDigest.getInstance("SHA-256").digest(bytes));
  }
  private static String digest(File file) throws Exception {
    MessageDigest digest = MessageDigest.getInstance("SHA-256");
    try (InputStream in = new FileInputStream(file)) {
      byte[] buffer = new byte[16384];
      int n;
      while ((n = in.read(buffer)) != -1) digest.update(buffer,0,n);
    }
    return hex(digest.digest());
  }
  private static String hex(byte[] hash) {
    StringBuilder hex = new StringBuilder(64);
    for (byte b : hash) {
      hex.append(Character.forDigit((b & 255) >>> 4, 16)).append(Character.forDigit(b & 15, 16));
    }
    return hex.toString();
  }

  static synchronized boolean syncIfNeeded(Context c, String base, String token) throws Exception {
    return sync(c, base, token, true);
  }

  static synchronized boolean sync(Context c, String base, String token) throws Exception {
    return sync(c, base, token, false);
  }

  private static boolean sync(Context c, String base, String token, boolean conditional) throws Exception {
    String expected = identity(base, token);
    File root = new File(new File(c.getFilesDir(), "theme-packs"), expected);
    root.mkdirs();
    JSONArray proposed;
    String tag;
    HttpURLConnection catalog = (HttpURLConnection) new URL(base + "/api/themes").openConnection();
    catalog.setConnectTimeout(3000);
    catalog.setReadTimeout(5000);
    catalog.setInstanceFollowRedirects(false);
    catalog.setRequestProperty("Authorization", "Bearer " + token);
    boolean reuse = conditional && expected.equals(validatedPc) && root.equals(snapshot.root)
        && catalogTag != null && android.os.SystemClock.elapsedRealtime() < nextInspection;
    if (reuse) catalog.setRequestProperty("If-None-Match", catalogTag);
    try {
      int code = catalog.getResponseCode();
      if (code == 404 || (reuse && code == 304)) return false;
      if (code != 200) throw new IOException("HTTP " + code);
      tag = catalog.getHeaderField("ETag");
      try (InputStream in = catalog.getInputStream()) {
        proposed = new JSONArray(new String(read(in, MAX_CATALOG), StandardCharsets.UTF_8));
      }
    } finally { catalog.disconnect(); }
    // Preserve the last committed version if a later download fails.
    File manifest = new File(root, "manifest.json");
    JSONArray previous = manifest.isFile()
        ? new JSONArray(new String(readFile(manifest, MAX_CATALOG), StandardCharsets.UTF_8))
        : new JSONArray();
    proposed = validateCatalog(proposed);
    HashMap<String, JSONObject> cached = new HashMap<>();
    Snapshot last = snapshot;
    if (root.equals(last.root)) {
      JSONArray ready = last.packs;
      for (int i = 0; i < ready.length(); i++) {
        JSONObject old = ready.getJSONObject(i);
        cached.put(old.getString("id"), old);
      }
    }
    boolean repaired = false;
    try {
      int total = 0;
      String selectedId = ScheduleManager.prefs(c).getString(PanelTheme.KEY, "classic");
      List<JSONObject> downloads = new ArrayList<>();
      for (int i = 0; i < proposed.length(); i++) {
        JSONObject pack = proposed.getJSONObject(i);
        if (pack.getString("id").equals(selectedId)) downloads.add(0,pack);
        else downloads.add(pack);
      }
      for (JSONObject p : downloads) {
        if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException();
        String id = p.getString("id"), ver = p.getString("version");
        File dir = new File(new File(root, id), ver);
        dir.mkdirs();
        int packTotal = 0;
        JSONArray assets = p.getJSONArray("assets");
        ArrayList<String> files = new ArrayList<>();
        files.add("theme.css");
        for (int j = 0; j < assets.length(); j++) files.add(assets.getString(j));
        JSONObject digests = p.optJSONObject("digests"), old = cached.get(id);
        for (String f : files) {
          int limit = f.equals("theme.css") ? MAX_CSS : MAX_ASSET;
          String sha = digests == null ? null : digests.getString(f);
          File target = new File(dir, f);
          if (target.isFile() && target.length() <= limit &&
              (sha == null || sha.equals(digest(target)))) {
            total += target.length();
            packTotal += target.length();
            if (packTotal > 32 * 1024 * 1024) throw new IOException("Pack too large");
            if (total > MAX_TOTAL) throw new IOException("Pack limit");
            continue;
          }
          // A CSS-only edit should not require a second download of every image.
          byte[] bytes = null;
          if (old != null && sha != null && !ver.equals(old.getString("version"))) {
            File prior = new File(new File(new File(root, id), old.getString("version")), f);
            if (prior.isFile() && prior.length() <= limit) {
              byte[] candidate = readFile(prior, limit);
              if (sha.equals(digest(candidate))) bytes = candidate;
            }
          }
          if (bytes == null) {
            bytes = fetch(base + "/theme-packs/" + id + "/" + f + "?v=" + ver, token, limit);
            if (sha != null && !sha.equals(digest(bytes))) throw new IOException("Invalid file content");
          }
          repaired = true;
          total += bytes.length;
          packTotal += bytes.length;
          if (packTotal > 32 * 1024 * 1024) throw new IOException("Pack too large");
          if (total > MAX_TOTAL) throw new IOException("Pack limit");
          File temp = new File(dir, f + ".tmp");
          try (FileOutputStream out = new FileOutputStream(temp)) {
            out.write(bytes);
            out.getFD().sync();
          }
          if (!temp.renameTo(target)) throw new IOException("Cannot commit asset");
        }
      }
      JSONArray complete = validateAvailable(root, proposed);
      if (complete.length() != proposed.length()) throw new IOException("Incomplete pack");
      // Do not publish data for a PC changed while the network request was in flight.
      android.content.SharedPreferences prefs = ScheduleManager.prefs(c);
      if (!expected.equals(
          identity(
              LanAddress.normalize(prefs.getString(DesktopLinkService.KEY_URL, "")),
              prefs.getString(DesktopLinkService.KEY_TOKEN, "")))) return false;
      if (!manifest.isFile() || !previous.toString().equals(proposed.toString())) {
        File temp = new File(root, "manifest.tmp");
        try (FileOutputStream out = new FileOutputStream(temp)) {
          out.write(proposed.toString().getBytes(StandardCharsets.UTF_8));
          out.getFD().sync();
        }
        android.system.Os.rename(temp.getAbsolutePath(), manifest.getAbsolutePath());
      }
      previous = complete;
      validatedPc = expected;
      catalogTag = tag != null && tag.matches("\"[a-fA-F0-9]{64}\"") ? tag : null;
      nextInspection = android.os.SystemClock.elapsedRealtime() + 600000;
      boolean changed = repaired ||
          !snapshot.packs.toString().equals(complete.toString()) || !root.equals(snapshot.root);
      if (!changed) return false;
      snapshot = new Snapshot(root, complete);
      publishThemes(complete);
      synchronized (PanelTheme.class) {
        String selected = prefs.getString(PanelTheme.KEY, "classic");
        if (!PanelTheme.isKnown(selected))
          prefs.edit().putString(PanelTheme.KEY, "classic").remove(PanelTheme.PENDING).apply();
      }
      return changed;
    } finally {
      prune(root, previous);
    }
  }

  /** Only remove unreferenced versions inside this PC's private cache. */
  private static void prune(File root, JSONArray keep) {
    HashSet<String> retained = new HashSet<>();
    for (int i = 0; i < keep.length(); i++) {
      JSONObject p = keep.optJSONObject(i);
      if (p != null) retained.add(p.optString("id") + "/" + p.optString("version"));
    }
    File[] ids = root.listFiles();
    if (ids == null) return;
    for (File id : ids) {
      // Never delete a custom theme directory shadowed by an app upgrade.
      if (!id.isDirectory() || !id.getName().matches(ID) || PanelTheme.isBuiltin(id.getName())) continue;
      File[] versions = id.listFiles();
      if (versions == null) continue;
      for (File version : versions) {
        if (version.isDirectory() && version.getName().matches(VERSION)
            && !retained.contains(id.getName() + "/" + version.getName())) {
          File[] files = version.listFiles();
          if (files != null) for (File file : files) if (file.isFile()) file.delete();
          version.delete();
        }
      }
      id.delete(); // Only succeeds if the directory is empty.
    }
    File temp = new File(root, "manifest.tmp");
    if (temp.isFile()) temp.delete();
  }

  static Object revision() { return snapshot; }

  static JSONArray descriptors() {
    Snapshot state = snapshot;
    JSONArray result = new JSONArray();
    try {
      for (int i = 0; i < state.packs.length(); i++) {
        JSONObject p = state.packs.getJSONObject(i);
        JSONObject d = new JSONObject();
        for (String k : new String[] {"id", "name", "description", "landscape", "version"})
          if (p.has(k)) d.put(k, p.get(k));
        d.put(
            "stylesheet", ORIGIN + p.getString("id") + "/" + p.getString("version") + "/theme.css");
        result.put(d);
      }
    } catch (Exception ignored) {
    }
    return result;
  }

  static WebResourceResponse response(String url) {
    try {
      Snapshot state = snapshot;
      if (!url.startsWith(ORIGIN) || state.root == null) return null;
      String[] parts = url.substring(ORIGIN.length()).split("/", -1);
      if (parts.length != 3 || !parts[0].matches(ID) || !parts[1].matches(VERSION)) return null;
      String f = parts[2];
      boolean allowed = false;
      for (int i = 0; i < state.packs.length(); i++) {
        JSONObject p = state.packs.getJSONObject(i);
        if (!parts[0].equals(p.getString("id")) || !parts[1].equals(p.getString("version")))
          continue;
        if (f.equals("theme.css")) allowed = true;
        JSONArray a = p.getJSONArray("assets");
        for (int j = 0; j < a.length(); j++) if (f.equals(a.getString(j))) allowed = true;
      }
      if (!allowed) return null;
      File file = new File(new File(new File(state.root, parts[0]), parts[1]), f);
      String ext = f.substring(f.lastIndexOf('.') + 1).toLowerCase(Locale.ROOT);
      String mime =
          ext.equals("css")
              ? "text/css"
              : ext.equals("woff2")
                  ? "font/woff2"
                  : ext.equals("woff")
                      ? "font/woff"
                      : ext.equals("jpg") || ext.equals("jpeg") ? "image/jpeg" : "image/" + ext;
      return new WebResourceResponse(
          mime,
          ext.equals("css") ? "UTF-8" : null,
          200,
          "OK",
          java.util.Collections.singletonMap("Access-Control-Allow-Origin", "*"),
          new FileInputStream(file));
    } catch (Exception e) {
      return null;
    }
  }
}
