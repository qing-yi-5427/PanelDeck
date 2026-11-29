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
      token = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
  private int checks;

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
                    boolean auth = false;
                    while ((x = in.readLine()) != null && !x.isEmpty())
                      if (x.equalsIgnoreCase("Authorization: Bearer " + token)) auth = true;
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
                    } else if (path.startsWith("/theme-packs/sample-pack/theme.css")) {
                      body = "body[data-theme=sample-pack]{background-color:rgb(1, 2, 3)}";
                      type = "text/css";
                    } else if (path.startsWith("/theme-packs/sample-pack/art.webp")) {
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
                                + "\r\nContent-Length: "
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

  @Override
  public void onStart() {
    Bundle result = new Bundle();
    int status = Activity.RESULT_CANCELED;
    Context c = getTargetContext();
    android.content.SharedPreferences p = ScheduleManager.prefs(c);
    String prevUrl = p.getString(DesktopLinkService.KEY_URL, ""),
        prevToken = p.getString(DesktopLinkService.KEY_TOKEN, ""),
        prevTheme = p.getString(PanelTheme.KEY, "classic");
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
      p.edit().putString(PanelTheme.KEY, "sample-pack").commit();
      deleted = true;
      check(ThemePacks.sync(c, base, token), "deletion sync");
      check(
          !PanelTheme.isKnown("sample-pack") && "classic".equals(p.getString(PanelTheme.KEY, "")),
          "deleted pack fallback");
      ThemePacks.load(c, base, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
      check(!PanelTheme.isKnown("sample-pack"), "PC identity isolation");
      result.putString(
          "stream", "PASS " + checks + " theme-pack tests including real WebView CSS\n");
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
          .commit();
      ThemePacks.load(c, prevUrl, prevToken);
    }
    finish(status, result);
  }
}
