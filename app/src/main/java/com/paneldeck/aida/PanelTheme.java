package com.paneldeck.aida;

/** Local display preferences. Theme IDs also form part of the bundled panel's JS contract. */
final class PanelTheme {
    static final String KEY = "panel_theme";
    static final String PENDING = "panel_theme_pending";
    static final String LOCAL_URL = "file:///android_asset/index.html";
    static String[] IDS = { "classic", "material", "winui", "flutter", "glass", "editorial", "ambient", "telemetry", "studio", "genshin", "starrail", "zzz", "teyvat", "express", "interknot" };
    static String[] NAMES = { "经典 · 仪表盘", "Material · 安卓", "WinUI · 微软", "Flutter · 清新卡片", "macOS · 玻璃质感", "纸页 · 数据周刊", "静夜 · 桌面时钟", "遥测 · 性能座舱", "拼贴 · 硬件工作室", "风起 · 元素罗盘", "光锥 · 银河时刻", "街区 · 荧光终端", "圣遗物 · 千岩词条", "星穹铁道", "六分街 · 深夜频道" };
    static String[] DESCRIPTIONS = {
            "保留经典仪表布局，放大数据和辅助文字。",
            "柔和配色、圆角卡片，参考安卓 Material 设计。",
            "清晰分区、细腻描边，参考微软 WinUI 设计。",
            "轻盈卡片与鲜明重点色，呈现 Flutter 应用常见的现代风格。",
            "半透明层次与柔和光感，参考 macOS 玻璃质感。",
            "暖纸色与编辑式排版，硬件数据像章节一样纵向排列。支持横屏重排。",
            "深色背景和大时钟，硬件数据收纳为紧凑条目，适合夜晚桌面。支持横屏重排。",
            "工业遥测风格，CPU 与 GPU 各占一条全宽数据轨道。支持横屏重排。",
            "非对称拼贴，突出 GPU 数据，功耗和内存组成独立信息块。支持横屏重排。",
            "夜色青与描金细线，罗盘式时钟居中，CPU 与 GPU 作为左右对称的命座卡片。支持横屏重排。",
            "深空星轨与列车车厢，CPU 与 GPU 沿一条竖向轨道逐节展开。支持横屏重排。",
            "黑白高对比与荧光青柠细线，分段式进度条呈现街区终端般的硬朗读数。支持横屏重排。",
            "以勋绩之花作物品图标，CPU 与 GPU 占用率作主词条，温度、风扇与频率分行显示。",
            "六块碎片分别显示 GPU 占用率、温度、风扇转速、频率、功耗和显存占用率，对应读数有效时节点点亮。",
            "奶油色 CRT 和荧光帧率读数，显示连接状态与帧时间。"
    };

    private static final String[] BUILTIN_IDS = IDS.clone(), BUILTIN_NAMES = NAMES.clone(), BUILTIN_DESCRIPTIONS = DESCRIPTIONS.clone();
    private PanelTheme() {}
    static boolean isBuiltin(String value) { for (String id : BUILTIN_IDS) if(id.equals(value)) return true; return false; }
    static synchronized void setPacks(String[] extraIds, String[] extraNames, String[] extraDescriptions) {
        int b = BUILTIN_IDS.length, n = extraIds.length;
        IDS = java.util.Arrays.copyOf(BUILTIN_IDS, b + n);
        NAMES = java.util.Arrays.copyOf(BUILTIN_NAMES, b + n);
        DESCRIPTIONS = java.util.Arrays.copyOf(BUILTIN_DESCRIPTIONS, b + n);
        System.arraycopy(extraIds, 0, IDS, b, n);
        System.arraycopy(extraNames, 0, NAMES, b, n);
        System.arraycopy(extraDescriptions, 0, DESCRIPTIONS, b, n);
    }
    static synchronized String[][] snapshot() {
        return new String[][] { IDS.clone(), NAMES.clone(), DESCRIPTIONS.clone() };
    }

    static boolean isKnown(String value) {
        for (String id : IDS) if (id.equals(value)) return true;
        return false;
    }

    static String normalize(String value) {
        for (String id : IDS) if (id.equals(value)) return id;
        return "classic";
    }

    static int indexOf(String value) {
        String safe = normalize(value);
        for (int i = 0; i < IDS.length; i++) if (IDS[i].equals(safe)) return i;
        return 0;
    }

    static String url(String value) { return LOCAL_URL + "#theme=" + normalize(value); }

    static boolean isLocalUrl(String url) {
        return LOCAL_URL.equals(url) || url != null && url.startsWith(LOCAL_URL + "#");
    }
}
