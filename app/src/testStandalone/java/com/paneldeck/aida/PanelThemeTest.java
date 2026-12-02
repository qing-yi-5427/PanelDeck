package com.paneldeck.aida;

public final class PanelThemeTest {
    public static void main(String[] args) throws Exception {
        int checks = 0;
        String[][] themes = PanelTheme.snapshot();
        if (themes[0].length != themes[1].length || themes[0].length != themes[2].length)
            throw new AssertionError("Theme IDs, names and descriptions must correspond");
        checks++;
        for (String id : themes[0]) {
            if (!PanelTheme.normalize(id).equals(id) || !PanelTheme.isLocalUrl(PanelTheme.url(id)))
                throw new AssertionError("Theme contract: " + id);
            checks++;
        }
        for (String bad : new String[] { null, "", "unknown", "');alert(1);//", "glass&token=secret" }) {
            if (!"classic".equals(PanelTheme.normalize(bad)) || !PanelTheme.url(bad).endsWith("#theme=classic"))
                throw new AssertionError("Unsafe theme value: " + bad);
            checks++;
        }
        for (String external : new String[] { null, "https://example.com/#theme=glass", "file:///android_asset/index.html.evil", "file:///android_asset/index.html/../other.html", "file:///android_asset/index.html?remote=true" }) {
            if (PanelTheme.isLocalUrl(external)) throw new AssertionError("External page accepted: " + external);
            checks++;
        }
        String[] packIds = new String[64];
        for (int i = 0; i < packIds.length; i++) packIds[i] = "test-" + i;
        PanelTheme.setPacks(packIds, packIds, packIds);
        String last = packIds[63];
        Thread writer = new Thread(() -> {
            for (int i = 0; i < 30000; i++) PanelTheme.setPacks(packIds, packIds, packIds);
        });
        writer.start();
        do {
            if (!PanelTheme.isKnown(last) || !PanelTheme.normalize(last).equals(last) || PanelTheme.indexOf(last) != themes[0].length + 63)
                throw new AssertionError("Catalog readers must always observe the complete pack");
        } while (writer.isAlive());
        writer.join();
        PanelTheme.setPacks(new String[0], new String[0], new String[0]);
        checks++;
        System.out.println("PASS: Theme whitelist, local URL recognition and invalid preference fallback (" + checks + " checks)");
    }
}
