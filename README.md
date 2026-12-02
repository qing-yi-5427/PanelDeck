# 曜屏 · PanelDeck

把闲置 Android 手机变成 Windows 电脑的桌面监控屏。玩游戏时看显示 FPS、帧时间和 1% Low，平时看时钟、温度、风扇和网速。电脑负责采集，手机通过局域网显示，USB 线只需供电。

**[下载 PC 和 Android 安装包](https://github.com/qing-yi-5427/PanelDeck/releases/latest)** · Windows x64 · Android 8.0 及以上

![拼贴主题在 Android 横屏中展示时钟、帧率、GPU、功耗、内存和 CPU](docs/images/phone-studio-landscape.webp)

## 手机主题

十五套内置主题使用同一组实时读数。十套独立布局支持横屏重排，其余五套横屏等比居中。以下预览均使用示例数据，六套游戏主题为浏览器渲染，其余为 Android 模拟器截图。[查看六套游戏主题的横竖屏预览](docs/game-themes.html)

| 经典 · 仪表盘 | 静夜 · 桌面时钟 | 拼贴 · 硬件工作室 |
| :---: | :---: | :---: |
| <img src="docs/images/phone-classic.webp" width="178" alt="经典主题"> | <img src="docs/images/phone-ambient.webp" width="178" alt="静夜主题"> | <img src="docs/images/phone-studio.webp" width="178" alt="拼贴主题"> |

<details>
<summary>展开另外十二套主题</summary>

| Material · 安卓 | WinUI · 微软 | Flutter · 清新卡片 |
| :---: | :---: | :---: |
| <img src="docs/images/phone-material.webp" width="178" alt="Material 主题"> | <img src="docs/images/phone-winui.webp" width="178" alt="WinUI 主题"> | <img src="docs/images/phone-flutter.webp" width="178" alt="Flutter 主题"> |

| macOS · 玻璃质感 | 纸页 · 数据周刊 | 遥测 · 性能座舱 |
| :---: | :---: | :---: |
| <img src="docs/images/phone-glass.webp" width="178" alt="玻璃主题"> | <img src="docs/images/phone-editorial.webp" width="178" alt="纸页主题"> | <img src="docs/images/phone-telemetry.webp" width="178" alt="遥测主题"> |

| 风起 · 元素罗盘 | 光锥 · 银河时刻 | 街区 · 荧光终端 |
| :---: | :---: | :---: |
| <img src="docs/images/game-genshin-portrait.webp" width="178" alt="风起主题"> | <img src="docs/images/game-starrail-portrait.webp" width="178" alt="光锥主题"> | <img src="docs/images/game-zzz-portrait.webp" width="178" alt="街区主题"> |

| 圣遗物 · 千岩词条 | 星穹铁道 | 六分街 · 深夜频道 |
| :---: | :---: | :---: |
| <img src="docs/images/game-teyvat-portrait.webp" width="178" alt="千岩词条主题"> | <img src="docs/images/game-express-portrait.webp" width="178" alt="星穹铁道主题"> | <img src="docs/images/game-interknot-portrait.webp" width="178" alt="深夜频道主题"> |

</details>

## 安装与新增主题

**安装现成主题**

1. 下载主题 ZIP，在 Windows 打开「设置与配对 → 面板外观 → 导入主题 ZIP」并选择文件。
2. 核对主题名称。同一 ID 已安装时，可确认更新或取消。导入后可预览横竖屏，再保存到已配对手机。手机下载完成后可以离线显示。
3. 2.10.0 用户可在「打开主题文件夹」中手动解压，使 `theme.json`、`theme.css` 和素材直接位于同一个主题子目录。

| 游戏 | 主题包一 | 主题包二 |
| --- | --- | --- |
| 原神 | [风起 · 元素罗盘](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-genshin.zip) | [圣遗物 · 千岩词条](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-teyvat.zip) |
| 崩坏：星穹铁道 | [光锥 · 银河时刻](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-starrail.zip) | [星穹铁道](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-express.zip) |
| 绝区零 | [街区 · 荧光终端](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-zzz.zip) | [六分街 · 深夜频道](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-interknot.zip) |

**制作自己的主题。** 仓库的 `theme/` 目录收录全部 15 套可安装主题。复制一套作为起点，同时修改文件夹名、清单 ID 和 CSS 选择器；添加素材时把文件名列入清单的 `assets`。从上一级压缩整个主题文件夹即可单独分发。更新同一套主题时沿用原 ID，解压覆盖后会同步到手机。[浏览全部主题与制作步骤](theme/) · [清单示例](themes/README.md#扩展主题包)

## 电脑端能做什么

**PC 2.9.5 · 桌面概览（示例读数）**

![标题栏选中「概览」，下方显示手机连接状态和 CPU、GPU 读数](docs/images/desktop-overview-2.9.5.webp)

**PC 2.9.5 · 主题选择**

![标题栏选中「设置与配对」，面板外观分区展示该版本的主题预览卡片](docs/images/desktop-themes-2.9.5.webp)

- **看硬件和游戏帧率。** 查看 CPU、GPU、内存、显存、功耗、温度、风扇及网速。帧率采集跟随前台全屏游戏，提供显示 FPS、平均帧时间与滚动 30 秒 1% Low。硬件未提供的读数显示为 `—`。
- **让手机跟着电脑亮灭。** 默认随电脑开关机和睡眠。也可跟随 Windows 报告的显示器状态，在收到点亮通知后延迟 0–60 秒再亮屏。
- **坐在电脑前换主题。** 打开“设置与配对 → 面板外观”，点击预览图并保存，已配对手机会同步。也可以在手机上向上滑动进入设置，直接更换主题。
- **回看刚才的游戏表现。** 在 PC 概览的“游戏会话回看”开始记录，停止后可在同一时间轴上查看 FPS、帧时间、滚动 1% Low、GPU 负载和温度。点击图表可定位到对应读数。

## 开始使用

1. 在 Windows 安装 `PanelDeck-PC-2.11.0-x64.msi`，从开始菜单打开「PanelDeck 曜屏」。启动助手会检查所需的 .NET 10 运行时。
2. 在手机安装 `PanelDeck-Android-2.11.0.apk`，首次启动选择连接曜屏电脑。两端接入同一可信局域网，在电脑“设置与配对 → 连接与配对”允许局域网连接，选择手机可达的地址并生成配对码。在手机扫码或输入地址和 8 位码，等待首条硬件读数。
3. 如需游戏 FPS 或更多硬件读数，在电脑概览中点击“授权完整读取”。也可在“采集与运行”启用登录后自动完整采集。

**从旧版升级时，显示器联动需要 PC 和 Android 两端一起升级。** 从托盘退出旧 PC 版后运行 MSI，手机覆盖安装可保留配对和主题。已开启自动完整采集的用户，在新版保留勾选并保存一次，按提示确认 UAC。随后在“手机屏幕 → 熄屏依据”选择“随电脑显示器”。

[电脑使用说明](desktop/README.md) · [手机权限与屏幕联动](docs/android.md) · [主题 HTML 编写指南](themes/README.md) · [本地构建](docs/development.md) · [AIDA64 兼容模式](docs/aida64-mode.md) · [第三方组件](desktop/THIRD-PARTY.md)
