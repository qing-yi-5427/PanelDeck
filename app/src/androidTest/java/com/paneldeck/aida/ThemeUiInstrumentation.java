package com.paneldeck.aida;

import android.app.Activity;
import android.app.Dialog;
import android.app.Instrumentation;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Bitmap;
import android.os.Bundle;
import android.os.SystemClock;
import android.view.View;
import android.view.MotionEvent;
import android.view.ViewGroup;
import android.webkit.WebView;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.Spinner;
import android.widget.TextView;

import java.io.File;
import java.io.FileOutputStream;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.util.concurrent.atomic.AtomicReference;

/** Test APK only: exercises this application's views without injecting global input. */
public final class ThemeUiInstrumentation extends Instrumentation {
    private MainActivity activity;
    private int checks;
    private int originalOrientation;
    private String originalTheme;
    private File output;

    private boolean linkedSmoke, linkedLandscape, requireCodex;
    @Override public void onCreate(Bundle arguments) {
        super.onCreate(arguments);
        linkedLandscape = arguments != null && "true".equals(arguments.getString("linkedLandscape"));
        requireCodex = arguments != null && "true".equals(arguments.getString("requireCodex"));
        linkedSmoke = linkedLandscape || arguments != null && "true".equals(arguments.getString("linkedSmoke"));
        start();
    }

    @Override public void onStart() {
        Bundle result = new Bundle();
        int resultCode = Activity.RESULT_CANCELED;
        try {
            // HyperOS may block activity launches from the test application's
            // background UID. The shell can open the app's existing standard
            // settings Intent; this grants no permissions and adds no app entry.
            ActivityMonitor monitor = addMonitor(MainActivity.class.getName(), null, false);
            // For a live paired device, the test host starts the activity after
            // this marker. It needs neither UiAutomation nor global input access.
            if (linkedSmoke) step("Ready for external activity launch");
            else try (android.os.ParcelFileDescriptor command = getUiAutomation().executeShellCommand(
                    "am start -W -a android.intent.action.APPLICATION_PREFERENCES -n com.paneldeck.aida/.MainActivity");
                 android.os.ParcelFileDescriptor.AutoCloseInputStream stream = new android.os.ParcelFileDescriptor.AutoCloseInputStream(command)) {
                byte[] buffer = new byte[1024];
                while (stream.read(buffer) != -1) { }
            }
            activity = (MainActivity) waitForMonitorWithTimeout(monitor, linkedSmoke ? 25000 : 10000);
            removeMonitor(monitor);
            require(activity != null, "Activity launch completed");
            originalOrientation = onMain(() -> activity.getRequestedOrientation());
            originalTheme = onMain(() -> ScheduleManager.prefs(activity).getString(PanelTheme.KEY, "classic"));
            if (linkedLandscape) {
                checkLinkedLandscape();
                result.putString("stream", "PASS " + checks + " paired checks, portrait, both landscape rotations and saved theme.\n");
                resultCode = Activity.RESULT_OK;
                return;
            }
            if (linkedSmoke) {
                checkLinkedPanel();
                result.putString("stream", "PASS " + checks + " checks on paired panel. Live readings, preview, return, swipe, settings, rotation and cancel.\n");
                resultCode = Activity.RESULT_OK;
                return;
            }
            output = new File(activity.getExternalFilesDir(null), "theme-ui-tests");
            if (!output.exists() && !output.mkdirs()) throw new AssertionError("Cannot create test output");
            await(() -> onMain(() -> dialog() != null && dialog().isShowing()), 8000, "Settings opens");
            WebView panel = onMain(() -> (WebView) field("panel"));
            // The picker can also open in URL mode on an unpaired emulator.
            // Load the bundled panel for this test without changing any saved settings.
            onMain(() -> {
                android.widget.Switch desktop = find(dialog().getWindow().getDecorView(), android.widget.Switch.class, "曜屏电脑端 · 局域网联动");
                if (desktop != null) desktop.setChecked(true);
                if (!PanelTheme.isLocalUrl(panel.getUrl())) panel.loadUrl(PanelTheme.url(originalTheme));
                return null;
            });
            await(() -> onMain(() -> (boolean) field("desktopPageReady")), 8000, "Local panel ready");
            Spinner picker = onMain(() -> find(dialog().getWindow().getDecorView(), Spinner.class, null));
            require(picker != null, "Theme picker exists");
            String[][] themes = PanelTheme.snapshot();
            require(picker.getCount() == themes[0].length, "All themes present");
            onMain(() -> {
                for (String id : new String[]{"flutter","petal","glass","opal"}) {
                    String variant = themes[1][PanelTheme.indexOf(id)].replaceFirst(" · ", "\n");
                    TextView tile = find(dialog().getWindow().getDecorView(), TextView.class, variant);
                    require(tile != null && tile.getLineCount() == 2, "Distinct thumbnail label for " + id);
                    checkText(tile, "Visible family and variant " + id);
                }
                return null;
            });
            measureRows(picker, themes);

            for (int index = 0; index < themes[0].length; index++) {
                final int position = index;
                onMain(() -> { picker.setSelection(position); return null; });
                await(() -> onMain(() -> themes[0][position].equals(field("activeTheme"))), 2000, "Theme selection applies");
                waitForIdleSync();
                AtomicReference<String> renderedTheme = new AtomicReference<>();
                onMain(() -> {
                    panel.evaluateJavascript("document.body.dataset.theme", renderedTheme::set);
                    return null;
                });
                await(() -> org.json.JSONObject.quote(themes[0][position]).equals(renderedTheme.get()),
                        2000, "WebView renders " + themes[0][position]);
                onMain(() -> {
                    TextView selected = (TextView) picker.getSelectedView();
                    checkText(selected, "Selected theme " + position);
                    TextView description = find(dialog().getWindow().getDecorView(), TextView.class, themes[2][position]);
                    require(description != null, "Selected description exists");
                    checkText(description, "Selected description " + position);
                    Button preview = find(dialog().getWindow().getDecorView(), Button.class, "全屏预览 4 秒");
                    require(preview != null && preview.getHeight() >= dp(48), "Preview has usable height");
                    preview.performClick();
                    return null;
                });
                await(() -> onMain(() -> !dialog().isShowing() && (boolean) field("themePreview")), 1000, "Preview hides settings");
                String id = themes[0][position];
                if (PanelTheme.isBuiltin(id)) checkRenderedPanel(panel, id, false, false);
                SystemClock.sleep(250);
                screenshot("preview-" + themes[0][position] + ".png");
                await(() -> onMain(() -> dialog().isShowing() && !(boolean) field("themePreview")), 5500, "Preview restores settings");
                require(onMain(() -> originalTheme.equals(ScheduleManager.prefs(activity).getString(PanelTheme.KEY, "classic"))), "Preview does not save preference");
            }
            SystemClock.sleep(1000);
            screenshot("settings-portrait.png");
            onMain(() -> { activity.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE); return null; });
            await(() -> onMain(() -> activity.getResources().getDisplayMetrics().widthPixels > activity.getResources().getDisplayMetrics().heightPixels), 5000, "Landscape configuration");
            SystemClock.sleep(1300);
            onMain(() -> {
                View root = dialog().getWindow().getDecorView();
                require(root.getWidth() <= activity.getResources().getDisplayMetrics().widthPixels, "Landscape dialog fits width");
                require(root.getHeight() <= activity.getResources().getDisplayMetrics().heightPixels, "Landscape dialog fits height");
                android.util.DisplayMetrics metrics = activity.getResources().getDisplayMetrics();
                int expectedVisibility = metrics.heightPixels / metrics.density < 480 ? View.GONE : View.VISIBLE;
                require(root.findViewWithTag("control-eyebrow").getVisibility() == expectedVisibility,
                        "Landscape header matches the available height");
                return null;
            });
            screenshot("settings-landscape.png");
            for (int index = 0; index < themes[0].length; index++) {
                String id = themes[0][index];
                if (!PanelTheme.isBuiltin(id)) continue;
                final int position = index;
                onMain(() -> {
                    find(dialog().getWindow().getDecorView(), Spinner.class, null).setSelection(position);
                    return null;
                });
                await(() -> onMain(() -> id.equals(field("activeTheme"))), 2000, "Landscape selection " + id);
                checkRenderedPanel(panel, id, true, false);
            }
            onMain(() -> { dialog().dismiss(); return null; });
            await(() -> onMain(() -> dialog() == null), 2000, "Settings dismissal completes");
            require(onMain(() -> originalTheme.equals(field("activeTheme"))), "Cancel restores saved theme");
            onMain(() -> { activity.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_PORTRAIT); return null; });
            await(() -> onMain(() -> activity.getResources().getDisplayMetrics().heightPixels > activity.getResources().getDisplayMetrics().widthPixels), 5000, "Portrait restored");
            onMain(() -> { invoke("showControlPanel"); return null; });
            await(() -> onMain(() -> dialog() != null && dialog().isShowing()), 2000, "Settings reopen in portrait");
            onMain(() -> {
                find(dialog().getWindow().getDecorView(), android.widget.Switch.class, "曜屏电脑端 · 局域网联动").setChecked(true);
                Spinner reopened = find(dialog().getWindow().getDecorView(), Spinner.class, null); reopened.performClick(); return null;
            });
            SystemClock.sleep(800);
            screenshot("theme-choices.png");
            result.putString("stream", "PASS " + checks + " checks. Screenshots: " + output.getAbsolutePath() + "\n");
            result.putString("screenshots", output.getAbsolutePath());
            result.putInt("checks", checks);
            resultCode = Activity.RESULT_OK;
        } catch (Throwable error) {
            result.putString("stream", "FAIL " + error + "\n" + android.util.Log.getStackTraceString(error));
        } finally {
            if (activity != null) runOnMainSync(() -> {
                try { if (dialog() != null) dialog().dismiss(); }
                catch (Exception ignored) { }
                activity.setRequestedOrientation(originalOrientation);
            });
            finish(resultCode, result);
        }
    }

    // Inspect the actual visible instrument panel. The compatibility markup is
    // always present and can otherwise make a failed renderer look successful.
    private void checkRenderedPanel(WebView panel, String id, boolean wide, boolean live) throws Exception {
        String expected = org.json.JSONObject.quote(id);
        String script = "(()=>{const root=document.getElementById('instruments').shadowRoot?.getElementById('panel');"
                + "if(!root || root.dataset.theme!==" + expected + " || !document.body.classList.contains('deck-active'))return false;"
                + "const compact=" + (id.equals("clock") || id.equals("game")) + ";"
                + "const keys=compact?['cpuLoad','cpuTemp','gpuLoad','gpuTemp','ramLoad','ramUsed']:"
                + "[...document.querySelectorAll('[data-key]')].map(e=>e.dataset.key);"
                + "if(!compact && keys.length!==19)return false;"
                + "if(root.dataset.theme==='game')keys.push('gameFps','gameFpsLow','gameFrameTime','netDownload','netUpload');"
                + "const visible=e=>{const r=e.getBoundingClientRect();return r.width>0 && r.height>0 && r.left>=-1 && r.top>=-1"
                + " && r.right<=innerWidth+1 && r.bottom<=innerHeight+1 && getComputedStyle(e).visibility!=='hidden'};"
                + "const fields=[...root.querySelectorAll('[data-k]')];"
                + "const extra=['keyboardBattery','mouseBattery','codexWeeklyRemaining','codexWeeklyReset',"
                + "'codexLastGlobalReset','codexForecast24h','codexForecast48h'];"
                + "const notice=root.querySelector('.deck-announcement');"
                + "if(!notice.hidden){extra.splice(4);if(!visible(notice)||!notice.querySelector('time').textContent"
                + "||!notice.querySelector('.deck-countdown').textContent)return false;}"
                + "if(!root.querySelector('.deck-five').hidden)extra.push('codexFiveHourRemaining','codexFiveHourReset');"
                + "if(!extra.every(k=>fields.some(n=>n.dataset.k===k && n.textContent && visible(n))))return false;"
                + "if(" + (requireCodex && live) + " && !extra.filter(k=>k.startsWith('codex')).every(k=>"
                + "fields.some(n=>n.dataset.k===k && n.dataset.available==='true')))return false;"
                + "return (innerWidth>innerHeight)===" + wide + " && root.classList.contains('" + (wide ? "wide" : "tall") + "')"
                + " && visible(root) && Math.abs(root.getBoundingClientRect().width-visualViewport.width)<1"
                + " && Math.abs(root.getBoundingClientRect().height-visualViewport.height)<1 && document.fonts.status==='loaded'"
                + " && [...keys,'time'].every(k=>fields.some(n=>n.dataset.k===k && n.textContent && visible(n)))"
                + " && (!" + live + " || (root.dataset.live==='true' && fields.some(n=>keys.includes(n.dataset.k)"
                + " && n.dataset.available==='true' && visible(n)) && !document.body.classList.contains('stale')))})()";
        await(() -> {
            AtomicReference<String> result = new AtomicReference<>();
            onMain(() -> { panel.evaluateJavascript(script, result::set); return null; });
            SystemClock.sleep(120);
            return "true".equals(result.get());
        }, live ? 10000 : 2500, "WebView instruments " + id + (wide ? " landscape" : " portrait"));
    }

    // Opt-in, in-app previews with the real WebView and display geometry. A hidden
    // draft keeps incoming PC updates live without saving or syncing a selection.
    private void checkLinkedLandscape() throws Exception {
        WebView panel = onMain(() -> (WebView) field("panel"));
        await(() -> onMain(() -> dialog() != null && dialog().isShowing() && (boolean) field("desktopPageReady")),
                10000, "Local panel and settings available");
        await(DesktopLinkService::connected, 15000, "Connected to paired PC");
        String layout = ScheduleManager.prefs(activity).getString(ThemeGallery.LAYOUT, "full");
        String[] ids = PanelTheme.snapshot()[0];
        Method select = MainActivity.class.getDeclaredMethod("applyPanelTheme", String.class);
        select.setAccessible(true);
        onMain(() -> {
            find(dialog().getWindow().getDecorView(), Button.class, "完整仪表").performClick();
            dialog().hide();
            invoke("applyScreenMode");
            return null;
        });
        int previous = -1;
        for (int orientation : new int[]{ActivityInfo.SCREEN_ORIENTATION_PORTRAIT, ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE,
                ActivityInfo.SCREEN_ORIENTATION_REVERSE_LANDSCAPE}) {
            final boolean wide = orientation != ActivityInfo.SCREEN_ORIENTATION_PORTRAIT;
            final int last = previous;
            onMain(() -> { activity.setRequestedOrientation(orientation); return null; });
            await(() -> onMain(() -> panel.getWidth() > 0 && panel.getHeight() > 0
                    && (panel.getWidth() > panel.getHeight()) == wide && panel.getDisplay().getRotation() != last
                    && field("dispatchedGeometry") != null), 7000, wide ? "Landscape display ready" : "Portrait display ready");
            previous = onMain(() -> panel.getDisplay().getRotation());
            step("Display rotation " + previous);
            for (int i = 0; i < PanelTheme.builtinCount(); i++) {
                String id = ids[i];
                onMain(() -> { select.invoke(activity, id); return null; });
                checkRenderedPanel(panel, id, wide, true);
                if (wide && i == 0) checkDisplayEdges(panel);
            }
        }
        onMain(() -> { dialog().dismiss(); return null; });
        await(() -> onMain(() -> dialog() == null && originalTheme.equals(field("activeTheme"))),
                3000, "Cancel restores active theme");
        require(layout.equals(ScheduleManager.prefs(activity).getString(ThemeGallery.LAYOUT, "full"))
                && originalTheme.equals(ScheduleManager.prefs(activity).getString(PanelTheme.KEY, "classic")),
                "Saved layout and theme retained");
    }

    private void checkDisplayEdges(WebView panel) throws Exception {
        await(() -> {
            AtomicReference<String> result = new AtomicReference<>();
            onMain(() -> {
                String geometry = (String) field("dispatchedGeometry");
                panel.evaluateJavascript("(()=>{const d=" + geometry + ";"
                        + "const s=document.getElementById('instruments').shadowRoot.getElementById('screen');"
                        + "if(!d||d.width<=d.height||Math.abs(d.width/d.height-innerWidth/innerHeight)>.02)return false;"
                        + "if(!d.corners.some(Boolean)&&!d.cutouts.length)return !s.hasAttribute('data-edges');"
                        + "const style=getComputedStyle(s),inset=k=>parseFloat(style.getPropertyValue('--'+k));"
                        + "return s.hasAttribute('data-edges') && ['tl','tr','br','bl'].every((k,i)=>"
                        + "Math.abs(inset('radius-'+k)-d.corners[i]*parseFloat(s.style.height)/d.height)<.1)"
                        + " && (inset('hole-left')>0)===d.cutouts.some(r=>r[2]<d.width/4)"
                        + " && (inset('hole-right')>0)===d.cutouts.some(r=>r[0]>.75*d.width)})()", result::set);
                return null;
            });
            SystemClock.sleep(120);
            return "true".equals(result.get());
        }, 3500, "WebView matches rotated window insets");
    }

    // Optional smoke test for a previously paired phone. Only interact with this
    // app's own views. No screenshots, cleared data, saved drafts or test servers.
    private void checkLinkedPanel() throws Exception {
        WebView panel = onMain(() -> (WebView) field("panel"));
        await(() -> onMain(() -> dialog() != null && dialog().isShowing() && (boolean) field("desktopPageReady")),
                10000, "Local panel and settings available");
        await(DesktopLinkService::connected, 15000, "Connected to paired PC");
        android.content.SharedPreferences prefs = ScheduleManager.prefs(activity);
        String layoutBefore = prefs.getString(ThemeGallery.LAYOUT, "full");
        java.util.Set<String> stars = new java.util.HashSet<>(prefs.getStringSet(ThemeGallery.FAVORITES, java.util.Collections.emptySet()));
        onMain(() -> {
            View root = dialog().getWindow().getDecorView();
            String star = stars.contains(originalTheme) ? "★" : "☆";
            require(find(root, Button.class, star).performClick(), "Toggle favorite in draft");
            require(find(root, Button.class, "收藏").performClick(), "Favorites filter");
            require(find(root, Button.class, "最近").performClick(), "Recent filter");
            require(find(root, Button.class, "全部").performClick(), "All filter");
            require(find(root, Button.class, "诊断连接").performClick(), "Read-only pairing diagnostic");
            return null;
        });
        await(() -> onMain(() -> find(dialog().getWindow().getDecorView(),Button.class,"诊断连接").isEnabled()),
                9500,"Diagnostic completed");
        onMain(() -> {
            Button preview = find(dialog().getWindow().getDecorView(), Button.class, "全屏预览 4 秒");
            require(preview != null && preview.performClick(), "Preview opens");
            return null;
        });
        await(() -> onMain(() -> !dialog().isShowing() && (boolean) field("themePreview")), 1000, "Preview visible");
        gesture(panel,0,-dp(96));
        await(() -> onMain(() -> !originalTheme.equals(field("activeTheme"))), 1000,"Left swipe advances preview");
        gesture(panel,0,dp(96));
        await(() -> onMain(() -> originalTheme.equals(field("activeTheme"))), 1000,"Right swipe restores preview");
        await(() -> onMain(() -> ((View)field("previewActions")).isShown()), 2100,"Preview actions available");
        onMain(() -> { find((View)field("previewActions"),Button.class,"返回").performClick(); return null; });
        await(() -> onMain(() -> dialog().isShowing() && !(boolean) field("themePreview")), 1800, "Button returns early");
        onMain(() -> { dialog().dismiss(); return null; });
        await(() -> MainActivity.panelVisible, 3000, "Visible after cancel");
        gesture(panel, dp(110));
        await(() -> onMain(() -> ((View)field("settingsButton")).isShown()), 1200, "Up swipe exposes settings");
        onMain(() -> { ((View)field("settingsButton")).performClick(); return null; });
        await(() -> onMain(() -> dialog() != null && dialog().isShowing() && !MainActivity.panelVisible), 1500, "Settings opened");
        onMain(() -> { dialog().dismiss(); return null; });
        for (boolean wide : new boolean[]{true, false}) {
            onMain(() -> { activity.setRequestedOrientation(wide ? ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE
                    : ActivityInfo.SCREEN_ORIENTATION_PORTRAIT); return null; });
            await(() -> onMain(() -> wide ? panel.getWidth() > panel.getHeight() : panel.getHeight() > panel.getWidth()),
                    7000, "Orientation changes");
            if (wide && !"full".equals(layoutBefore)) checkRenderedPanel(panel, layoutBefore, true, true);
            else if (PanelTheme.isBuiltin(originalTheme)) checkRenderedPanel(panel, originalTheme, wide, true);
            else await(() -> {
                AtomicReference<String> okay = new AtomicReference<>();
                onMain(() -> {
                    panel.evaluateJavascript("(()=>{const r=document.getElementById('panel').getBoundingClientRect();"
                            + "return (innerWidth>innerHeight)===" + wide + " && r.width>0 && r.height>0 && r.left>=-1 && r.top>=-1"
                            + " && r.right<=innerWidth+1 && r.bottom<=innerHeight+1 && document.querySelectorAll('[data-key]').length===19"
                            + " && !!document.querySelector('[data-available=true]') && !document.body.classList.contains('stale')})()", okay::set);
                    return null;
                });
                SystemClock.sleep(130);
                return "true".equals(okay.get());
            }, 18000, "Live panel inside viewport");
            if (wide) {
                gesture(panel,dp(110));
                onMain(() -> { ((View)field("settingsButton")).performClick(); return null; });
                for (String[] choice : new String[][] {{"游戏优先","game"},{"时钟优先","clock"},{"完整仪表","full"}}) {
                    onMain(() -> {
                        View root = dialog().getWindow().getDecorView();
                        require(find(root, Button.class,choice[0]).performClick(), "Choose " + choice[1]);
                        find(root,Button.class,"全屏预览 4 秒").performClick();
                        return null;
                    });
                    String scene = choice[1].equals("full") ? originalTheme : choice[1];
                    if (!choice[1].equals("full") || PanelTheme.isBuiltin(scene)) checkRenderedPanel(panel, scene, true, true);
                    else await(() -> onMain(() -> originalTheme.equals(field("activeTheme"))), 1800, "Custom theme restored");
                    gesture(panel,0);
                    await(() -> onMain(() -> dialog().isShowing()),1500,"Preview closed");
                }
                onMain(() -> {dialog().dismiss();return null;});
            }
        }
        require(layoutBefore.equals(prefs.getString(ThemeGallery.LAYOUT,"full")) && stars.equals(
                prefs.getStringSet(ThemeGallery.FAVORITES,java.util.Collections.emptySet())), "Draft layout and favorites discarded");
        require(MainActivity.panelVisible && DesktopLinkService.connected(), "Still connected and visible");
        require(onMain(() -> originalTheme.equals(ScheduleManager.prefs(activity).getString(PanelTheme.KEY, "classic"))),
                "Saved theme retained");
    }

    private void gesture(WebView panel, int distance) throws Exception {
        gesture(panel,distance,0);
    }
    private void gesture(WebView panel, int distance, int horizontal) throws Exception {
        long start = SystemClock.uptimeMillis();
        for (int i = 0; i <= 5; i++) {
            final int step = i;
            onMain(() -> {
                MotionEvent event = MotionEvent.obtain(start, SystemClock.uptimeMillis(),
                        step == 0 ? MotionEvent.ACTION_DOWN : step == 5 ? MotionEvent.ACTION_UP : MotionEvent.ACTION_MOVE,
                        panel.getWidth() / 2f + horizontal * step / 5f, panel.getHeight() * .72f - distance * step / 5f, 0);
                try { panel.dispatchTouchEvent(event); } finally { event.recycle(); }
                return null;
            });
            SystemClock.sleep(24);
        }
    }

    private void measureRows(Spinner picker, String[][] themes) throws Exception {
        onMain(() -> {
            for (int width : new int[] { 220, 280, 520 }) for (float textScale : new float[] { 1f, 1.3f }) {
                for (int position = 0; position < themes[0].length; position++) {
                    TextView row = (TextView) picker.getAdapter().getDropDownView(position, null, new FrameLayout(activity));
                    row.setTextSize(android.util.TypedValue.COMPLEX_UNIT_PX, row.getTextSize() * textScale);
                    row.measure(View.MeasureSpec.makeMeasureSpec(dp(width), View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(0, View.MeasureSpec.UNSPECIFIED));
                    row.layout(0, 0, dp(width), row.getMeasuredHeight());
                    checkText(row, "Option " + position + " width " + width + " scale " + textScale);
                    require(row.getText().toString().contains(themes[2][position]), "Choice contains description");
                }
            }
            return null;
        });
    }

    private void checkText(TextView view, String label) {
        require(view.getLayout() != null, label + " has layout");
        int lines = view.getLayout().getLineCount();
        require(lines > 0 && view.getLayout().getLineBottom(lines - 1) <= view.getHeight() - view.getCompoundPaddingTop() - view.getCompoundPaddingBottom(), label + " has no vertical clipping");
        for (int i = 0; i < lines; i++) require(view.getLayout().getEllipsisCount(i) == 0, label + " has no ellipsis");
    }

    private void screenshot(String name) throws Exception {
        Bitmap bitmap = getUiAutomation().takeScreenshot();
        require(bitmap != null, "Screenshot available");
        try (FileOutputStream file = new FileOutputStream(new File(output, name))) { bitmap.compress(Bitmap.CompressFormat.PNG, 100, file); }
        finally { bitmap.recycle(); }
    }

    private int dp(int value) { return Math.round(value * activity.getResources().getDisplayMetrics().density); }
    private void step(String label) {
        if (!linkedSmoke) return;
        Bundle update = new Bundle();
        update.putString("stream", label + "\n");
        sendStatus(1, update);
    }
    private void require(boolean condition, String label) { if (!condition) throw new AssertionError(label); checks++; step(label); }
    private Dialog dialog() throws Exception { return (Dialog) field("controlDialog"); }
    private Object field(String name) throws Exception { Field field = MainActivity.class.getDeclaredField(name); field.setAccessible(true); return field.get(activity); }
    private void invoke(String name) throws Exception { Method method = MainActivity.class.getDeclaredMethod(name); method.setAccessible(true); method.invoke(activity); }
    private <T> T onMain(CheckedSupplier<T> operation) throws Exception {
        AtomicReference<T> value = new AtomicReference<>();
        AtomicReference<Throwable> error = new AtomicReference<>();
        runOnMainSync(() -> { try { value.set(operation.get()); } catch (Throwable e) { error.set(e); } });
        if (error.get() != null) throw new Exception(error.get());
        return value.get();
    }
    private void await(CheckedSupplier<Boolean> condition, long timeout, String label) throws Exception {
        long end = SystemClock.uptimeMillis() + timeout;
        while (SystemClock.uptimeMillis() < end) { if (condition.get()) { checks++; step(label); return; } SystemClock.sleep(60); }
        throw new AssertionError("Timed out: " + label);
    }
    private <T extends View> T find(View view, Class<T> type, String text) {
        if (type.isInstance(view) && (text == null || view instanceof TextView && text.contentEquals(((TextView) view).getText()))) return type.cast(view);
        if (view instanceof ViewGroup) for (int i = 0; i < ((ViewGroup) view).getChildCount(); i++) {
            T found = find(((ViewGroup) view).getChildAt(i), type, text);
            if (found != null) return found;
        }
        return null;
    }
    private interface CheckedSupplier<T> { T get() throws Exception; }
}
