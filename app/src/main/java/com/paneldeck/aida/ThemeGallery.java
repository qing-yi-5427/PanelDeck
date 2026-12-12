package com.paneldeck.aida;

import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.HorizontalScrollView;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.Spinner;
import android.widget.TextView;
import java.io.InputStream;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.Executors;
import java.util.concurrent.ExecutorService;

/** The picker, strip and swipe gesture all use the dialog's frozen theme catalog. */
final class ThemeGallery {
    static final String LAYOUT = "panel_landscape_layout";
    static final String FAVORITES = "panel_favorites", RECENT = "panel_recent";
    private static final String[] LAYOUT_IDS = {"clock", "game", "full"};
    private static final int INK = 0xff161d21, MUTED = 0xff53605a, SIGNAL = 0xffc8ff33;
    private static final ExecutorService IMAGES = Executors.newSingleThreadExecutor();
    private static final android.util.LruCache<String,Bitmap> CACHE = new android.util.LruCache<>(PanelTheme.builtinCount());
    private final Context context;
    private final Spinner picker;
    private final String[] ids, names;
    private final LinearLayout row;
    private final HorizontalScrollView strip;
    private final Button[] filters = new Button[3], layouts = new Button[3];
    private final Button favorite;
    private final List<Integer> visible = new ArrayList<>();
    private final Set<String> favorites;
    private final List<String> recent;
    private int filter, selected;
    private String layout;

    ThemeGallery(LinearLayout host, Spinner picker, String[][] catalog, java.util.function.Consumer<String> applyLayout) {
        this.context = host.getContext();
        this.picker = picker;
        ids = catalog[0]; names = catalog[1];
        selected = picker.getSelectedItemPosition();
        SharedPreferences prefs = ScheduleManager.prefs(context);
        layout = prefs.getString(LAYOUT, "full");
        favorites = new HashSet<>(prefs.getStringSet(FAVORITES, java.util.Collections.emptySet()));
        recent = new ArrayList<>(Arrays.asList(prefs.getString(RECENT, "").split(",")));
        remember(ids[selected]);
        TextView heading = label("横屏布局   ·   竖屏始终使用完整主题");
        heading.setPadding(0, dp(4), 0, dp(4));
        host.addView(heading);
        LinearLayout modes = new LinearLayout(context);
        host.addView(modes);
        String[] display = {"时钟优先","游戏优先","完整仪表"};
        for (int i = 0; i < display.length; i++) {
            int index = i;
            layouts[i] = button(modes, display[i], v -> {
                layout = LAYOUT_IDS[index]; styleModes(); applyLayout.accept(layout);
            });
        }
        styleModes();
        LinearLayout tabs = new LinearLayout(context);
        tabs.setPadding(0,dp(6),0,dp(4)); host.addView(tabs);
        String[] labels = {"全部","收藏","最近"};
        for (int i = 0; i < labels.length; i++) {
            int index = i;
            filters[i] = button(tabs, labels[i], v -> { filter = index; rebuild(); });
        }
        favorite = button(tabs, "☆", v -> {
            if (!favorites.add(ids[selected])) favorites.remove(ids[selected]);
            if (filter == 1) rebuild(); else select(selected);
        });
        strip = new HorizontalScrollView(context);
        strip.setHorizontalScrollBarEnabled(false);
        row = new LinearLayout(context);
        strip.addView(row);
        host.addView(strip);
        rebuild();
    }

    private void styleModes() {
        for (int i = 0; i < layouts.length; i++) style(layouts[i], LAYOUT_IDS[i].equals(layout));
    }
    void useFullLayout() {
        layout = "full";
        styleModes();
    }
    private void remember(String id) {
        recent.removeIf(value -> id.equals(value) || !PanelTheme.isKnown(value));
        recent.add(0, id);
        while (recent.size() > 6) recent.remove(recent.size()-1);
    }
    void save(SharedPreferences.Editor edit, String theme) {
        remember(theme);
        edit.putString(LAYOUT, layout).putStringSet(FAVORITES, new HashSet<>(favorites)).putString(RECENT, String.join(",", recent));
    }
    private int dp(int value) { return Math.round(value * context.getResources().getDisplayMetrics().density); }
    private TextView label(String value) {
        TextView text = new TextView(context);
        text.setText(value); text.setTextSize(12); text.setTextColor(MUTED);
        return text;
    }
    private Button button(LinearLayout parent, String label, View.OnClickListener click) {
        Button b = new Button(context);
        b.setText(label); b.setTextSize(13); b.setPadding(dp(2),dp(4),dp(2),dp(4));
        b.setStateListAnimator(null); b.setMinWidth(0); b.setMinimumWidth(0); b.setMinHeight(dp(48));
        b.setOnClickListener(click);
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(0,-2,1);
        p.setMargins(dp(1),0,dp(1),0);
        parent.addView(b,p);
        return b;
    }
    private GradientDrawable box(int color, boolean outlined) {
        GradientDrawable shape = new GradientDrawable();
        shape.setColor(color); shape.setCornerRadius(dp(10));
        if (outlined) shape.setStroke(dp(2),INK);
        return shape;
    }
    private void style(Button b, boolean selected) {
        b.setSelected(selected);
        b.setTextColor(selected ? Color.WHITE : INK);
        b.setBackground(new android.graphics.drawable.RippleDrawable(
                android.content.res.ColorStateList.valueOf(0x33527468), box(selected ? INK : 0xfff0f2ed,false),null));
    }
    private void rebuild() {
        for (int i = 0; i < filters.length; i++) style(filters[i], filter == i);
        row.removeAllViews(); visible.clear();
        if (filter == 2) {
            for (String id : recent) {
                int index = Arrays.asList(ids).indexOf(id);
                if (index >= 0) visible.add(index);
            }
        } else {
            for (int i = 0; i < ids.length; i++)
                if (filter != 1 || favorites.contains(ids[i])) visible.add(i);
        }
        if (visible.isEmpty()) {
            TextView empty = label("选择主题后，点 ☆ 加入收藏");
            empty.setPadding(dp(4),dp(16),0,dp(16)); row.addView(empty);
        }
        for (int index : visible) {
            LinearLayout tile = new LinearLayout(context);
            tile.setOrientation(LinearLayout.VERTICAL); tile.setGravity(Gravity.CENTER);
            tile.setPadding(dp(5),dp(5),dp(5),dp(5));
            String id = ids[index];
            if (PanelTheme.isBuiltin(id)) {
                ImageView image = new ImageView(context);
                image.setScaleType(ImageView.ScaleType.FIT_CENTER);
                tile.addView(image,dp(76),dp(98));
                Bitmap thumbnail = CACHE.get(id);
                if (thumbnail != null) image.setImageBitmap(thumbnail);
                else IMAGES.execute(() -> {
                    try (InputStream in = context.getAssets().open(id + ".png")) {
                        Bitmap bitmap = BitmapFactory.decodeStream(in);
                        if (bitmap == null) return;
                        CACHE.put(id,bitmap);
                        image.post(() -> image.setImageBitmap(bitmap));
                    } catch (java.io.IOException ignored) { }
                });
            } else {
                TextView custom = label("电脑主题\n全屏预览");
                custom.setGravity(Gravity.CENTER); tile.addView(custom,dp(76),dp(98));
            }
            // Show both the family and variant so the two Flutter and macOS
            // designs remain distinguishable even before the images decode.
            TextView name = label(names[index].replaceFirst(" · ", "\n"));
            name.setLines(2); name.setEllipsize(android.text.TextUtils.TruncateAt.END);
            name.setGravity(Gravity.CENTER); name.setTextColor(INK);
            tile.addView(name,-1,-2);
            tile.setContentDescription(names[index]); tile.setFocusable(true);
            tile.setOnClickListener(v -> { picker.setSelection(index); select(index); });
            LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(dp(100),-2);
            p.rightMargin = dp(6); row.addView(tile,p);
        }
        strip.scrollTo(0,0);
        select(selected);
    }
    void select(int index) {
        selected = index;
        boolean star = favorites.contains(ids[index]);
        favorite.setText(star ? "★" : "☆"); favorite.setTextSize(20);
        favorite.setContentDescription((star ? "取消收藏 " : "收藏 ") + names[index]);
        style(favorite, star);
        for (int i=0; i<visible.size(); i++) {
            View tile = row.getChildAt(i);
            boolean active = visible.get(i) == index;
            tile.setSelected(active);
            tile.setBackground(box(active ? SIGNAL : 0xfff3f5f2,active));
            if (active) strip.post(() -> {
                if (tile.getParent() == row && tile.isSelected())
                    strip.smoothScrollTo(Math.max(0,tile.getLeft() - (strip.getWidth()-tile.getWidth())/2),0);
            });
        }
    }
    String step(int delta) {
        if (visible.isEmpty()) return ids[selected];
        int position = visible.indexOf(selected);
        if (position < 0) position = delta < 0 ? 0 : -1;
        int target = visible.get(Math.floorMod(position + delta, visible.size()));
        picker.setSelection(target); select(target);
        return ids[target];
    }
}
