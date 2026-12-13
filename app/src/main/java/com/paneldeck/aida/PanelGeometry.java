package com.paneldeck.aida;

import java.util.Arrays;

/** Window coordinates in physical pixels, clipped to the actual WebView. */
final class PanelGeometry {
    private final int left, top, width, height;
    private final int[] corners = new int[4]; // Android order: TL, TR, BR, BL
    private final StringBuilder cutouts = new StringBuilder();

    PanelGeometry(int left, int top, int width, int height) {
        this.left = left;
        this.top = top;
        this.width = width;
        this.height = height;
    }

    void corner(int position, int radius, int centerX, int centerY) {
        int x = centerX - left, y = centerY - top;
        int insetX = Math.max(0, radius - (position == 0 || position == 3 ? x : width - x));
        int insetY = Math.max(0, radius - (position < 2 ? y : height - y));
        // Fit a circle tangent to both view edges and the original screen arc.
        // Round its radius up so a partially clipped corner never hides text.
        int tangent = (int) Math.sqrt(2.0 * insetX * insetY);
        corners[position] = Math.max(0, radius - insetX - insetY - tangent);
    }

    void cutout(int x1, int y1, int x2, int y2) {
        int l = Math.max(0, x1 - left), t = Math.max(0, y1 - top);
        int r = Math.min(width, x2 - left), b = Math.min(height, y2 - top);
        if (l >= r || t >= b) return;
        if (cutouts.length() > 0) cutouts.append(',');
        cutouts.append('[').append(l).append(',').append(t).append(',').append(r).append(',').append(b).append(']');
    }

    String json() {
        return "{\"width\":" + width + ",\"height\":" + height
                + ",\"corners\":" + Arrays.toString(corners) + ",\"cutouts\":[" + cutouts + "]}";
    }
}
