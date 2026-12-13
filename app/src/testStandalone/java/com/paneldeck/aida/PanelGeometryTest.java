package com.paneldeck.aida;

public final class PanelGeometryTest {
    private static int checks;

    private static void expect(PanelGeometry panel, String json) {
        if (!json.equals(panel.json())) throw new AssertionError("Unexpected geometry: " + panel.json());
        checks++;
    }

    private static PanelGeometry redmi(int left, int top, int width, int height) {
        PanelGeometry panel = new PanelGeometry(left, top, width, height);
        panel.corner(0, 174, 174, 174);
        panel.corner(1, 174, 2434, 174);
        panel.corner(2, 174, 2434, 1026);
        panel.corner(3, 174, 174, 1026);
        return panel;
    }

    public static void main(String[] args) {
        PanelGeometry landscape = redmi(0, 0, 2608, 1200);
        landscape.cutout(0, 564, 144, 636);
        expect(landscape, "{\"width\":2608,\"height\":1200,\"corners\":[174, 174, 174, 174],\"cutouts\":[[0,564,144,636]]}");

        PanelGeometry reverse = redmi(0, 0, 2608, 1200);
        reverse.cutout(2464, 564, 2608, 636);
        expect(reverse, "{\"width\":2608,\"height\":1200,\"corners\":[174, 174, 174, 174],\"cutouts\":[[2464,564,2608,636]]}");

        // A narrower window already outside the cutout must not be inset twice.
        PanelGeometry inset = redmi(144, 0, 2464, 1200);
        inset.cutout(0, 564, 144, 636);
        expect(inset, "{\"width\":2464,\"height\":1200,\"corners\":[30, 174, 174, 30],\"cutouts\":[]}");

        // A bottom warning removes both bottom corners.
        expect(redmi(0, 0, 2608, 1000), "{\"width\":2608,\"height\":1000,\"corners\":[174, 174, 0, 0],\"cutouts\":[]}");

        expect(redmi(10, 10, 2588, 1180), "{\"width\":2588,\"height\":1180,\"corners\":[140, 140, 140, 140],\"cutouts\":[]}");
        PanelGeometry subview = redmi(64, 64, 2480, 1072);
        subview.cutout(0, 564, 144, 636);
        subview.cutout(2464, 564, 2608, 636);
        expect(subview, "{\"width\":2480,\"height\":1072,\"corners\":[0, 0, 0, 0],\"cutouts\":[[0,500,80,572],[2400,500,2480,572]]}");

        PanelGeometry portrait = new PanelGeometry(0, 0, 1200, 2608);
        portrait.cutout(564, 0, 636, 144);
        expect(portrait, "{\"width\":1200,\"height\":2608,\"corners\":[0, 0, 0, 0],\"cutouts\":[[564,0,636,144]]}");

        PanelGeometry asymmetric = new PanelGeometry(0, 0, 1920, 1080);
        asymmetric.corner(0, 32, 32, 32);
        asymmetric.corner(1, 44, 1876, 44);
        asymmetric.corner(2, 48, 1872, 1032);
        asymmetric.corner(3, 60, 60, 1020);
        expect(asymmetric, "{\"width\":1920,\"height\":1080,\"corners\":[32, 44, 48, 60],\"cutouts\":[]}");
        expect(new PanelGeometry(1920, 0, 1920, 1080), "{\"width\":1920,\"height\":1080,\"corners\":[0, 0, 0, 0],\"cutouts\":[]}");
        System.out.println("PASS " + checks + " panel geometry checks");
    }
}
