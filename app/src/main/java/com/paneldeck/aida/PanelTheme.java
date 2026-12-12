package com.paneldeck.aida;

/** Local display preferences. Theme IDs also form part of the bundled panel's JS contract. */
final class PanelTheme {
    static final String KEY = "panel_theme";
    static final String PENDING = "panel_theme_pending";
    static final String LOCAL_URL = "file:///android_asset/index.html";
    private static final String[] IDS = { "classic", "material", "winui", "flutter", "petal", "glass", "opal", "editorial", "ambient", "telemetry", "studio", "cobalt", "genshin", "starrail", "zzz", "teyvat", "express", "interknot" };
    private static final String[] NAMES = { "曜石双擎 · 经典仪表", "花时 · Material", "云绸 · WinUI", "Flutter · 跃迁", "Flutter · 清新卡片", "macOS · 熔光", "macOS · 柔光玻璃", "铅印时刻 · 数据周刊", "暮光湖畔 · 静夜", "红线疾驰 · 遥测", "拼贴 · 硬件工作室", "钴蓝回环 · 立体拼贴", "冰之女皇 · 原神", "三月七 · 崩坏：星穹铁道", "空洞深潜 · 绝区零", "千岩牢固 · 原神", "卡芙卡 · 崩坏：星穹铁道", "六分街 · 绝区零" };
    private static final String[] DESCRIPTIONS = {
            "黑金刻度与双圆仪表，CPU 和 GPU 对称呈现。",
            "珊瑚色花盘显示帧率，柔和彩色卡片区分两组硬件。",
            "蓝色飘带下方展示帧率曲线和两列硬件读数。",
            "折纸飞鸟和大号斜体帧率，搭配青色与粉色负载图。",
            "浅色卡片配蓝绿和粉紫色块，分别呈现帧率、负载与温度。",
            "暖紫光带与半透明仪表，弧形刻度显示负载。",
            "柔和的蓝粉折光穿过透明玻璃，搭配大时钟、双负载环和帧率曲线。",
            "暖白纸面、朱红印纹和报刊排版，突出帧率与温度。",
            "日落湖面衬托大时钟，下方展示帧率、温度和负载曲线。",
            "高对比赛车仪表，突出帧率走势和分段负载条。",
            "保留暖纸底和深绿显卡主卡，新增 GPU 负载曲线和两组功耗趋势。",
            "钴蓝主画面与金属回环，下方用黑白对照卡片显示 GPU 和 CPU。",
            "至冬的安娜丝塔夏与冰元素纹饰，冰蓝和金色仪表区分两组负载。",
            "三月七与星轨通票，帧率、帧时间和 1% Low 印在票面。",
            "H.D.D. 电视墙显示帧率曲线，橙蓝终端显示处理器和显卡状态。",
            "勋绩之花与圣遗物详情页，主副词条分别显示占用率和硬件读数。",
            "六枚星魂对应 GPU 占用率、温度、风扇、频率、功耗和显存占用率，有数据时点亮。",
            "Random Play 录像店夜景，两盘 VHS 分别显示 CPU 和 GPU 读数。"
    };

    private static volatile String[][] catalog = { IDS, NAMES, DESCRIPTIONS };

    private PanelTheme() {}

    static int builtinCount() { return IDS.length; }
    static boolean isBuiltin(String value) {
        for (String id : IDS) if (id.equals(value)) return true;
        return false;
    }
    static synchronized void setPacks(String[] extraIds, String[] extraNames, String[] extraDescriptions) {
        catalog = new String[][] { append(IDS, extraIds), append(NAMES, extraNames),
                append(DESCRIPTIONS, extraDescriptions) };
    }
    private static String[] append(String[] builtins, String[] extra) {
        String[] all = java.util.Arrays.copyOf(builtins, builtins.length + extra.length);
        System.arraycopy(extra, 0, all, builtins.length, extra.length);
        return all;
    }
    static String[][] snapshot() {
        String[][] current = catalog;
        return new String[][] { current[0].clone(), current[1].clone(), current[2].clone() };
    }
    static boolean isKnown(String value) {
        for (String id : catalog[0]) if (id.equals(value)) return true;
        return false;
    }
    static String normalize(String value) { return isKnown(value) ? value : "classic"; }

    static int indexOf(String value) {
        String[] ids = catalog[0];
        for (int i = 0; i < ids.length; i++) if (ids[i].equals(value)) return i;
        return 0;
    }

    static String url(String value) { return LOCAL_URL + "#theme=" + normalize(value); }

    static boolean isLocalUrl(String url) {
        return LOCAL_URL.equals(url) || url != null && url.startsWith(LOCAL_URL + "#");
    }
}
