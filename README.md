# 曜屏 · PanelDeck

把闲置 Android 手机变成 Windows 电脑的桌面监控屏。玩游戏时看显示 FPS、帧时间和 1% Low，平时看时钟、温度、风扇和网速。电脑负责采集，手机通过局域网显示，USB 线只需供电。

**[下载 PC 和 Android 安装包](https://github.com/qing-yi-5427/PanelDeck/releases/latest)** · Windows x64 · Android 8.0 及以上

![拼贴主题在手机横屏中展示时钟、帧率、GPU、功耗、内存和 CPU](docs/images/phone-studio-landscape.webp)

## 键鼠电量与 Codex

手机底部显示 HYZEN67 键盘和 ATK A9 Ultimate 鼠标电量。启动后按键或移动鼠标即可读取，空闲满一分钟后再次操作会更新。键盘使用 2.4 GHz 接收器，鼠标支持接收器和有线连接。没有读数时显示「—」。

使用已登录 Codex 的 Windows 账户正常启动曜屏。从 Android 2.13.2 起，数字和进度条都表示本周剩余额度。有 5 小时额度的账户还会显示该窗口的剩余百分比。各自的个人重置时间按手机所在时区显示。电脑端 2.13.1 可继续使用。

[Codex Reset](https://codex-reset.com/zh/) 有明确的全局重置预告时，面板显示本地时间和倒计时。平时显示上次全局重置、距今时长和未来 24／48 小时内出现全局重置或新增储备重置的概率。个人额度、登录凭据和键鼠数据均不会发送给预测站点。[数据来源与刷新规则](desktop/README.md#手机状态栏)

## 手机主题

[下载离线互动预览](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-Preview.html) · [竖屏总览](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-portrait.webp) · [横屏总览](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-landscape.webp) · [游戏主题与图像来源](docs/next/README.md)

2.13.2 内置 **18 套主题**，横竖屏分别排版。键鼠电量和 Codex 剩余额度会随主题切换为仪表环、分栏、色卡或车票等样式。横屏默认显示「完整仪表」，旧版已保存的布局会保留。在手机上向上滑动，打开「设置 → 面板外观」，还可以选择「时钟优先」或「游戏优先」。点「全屏预览 4 秒」后左右滑动对比，满意后点「应用外观」。

横屏会按屏幕比例铺满画面。手机根据系统报告的圆角和前置摄像头位置调整卡片边界、分隔线和文字，向另一侧旋转时会自动换边。用电脑预览或打开离线预览，可选「K90 Pro Max · 左孔」或「K90 Pro Max · 右孔」查看效果。

「拼贴 · 硬件工作室」沿用暖纸底、深绿 GPU 主卡和橙白功耗卡。竖屏把显卡负载曲线放在大读数下方，横屏并列显示两组功耗趋势。「钴蓝回环」则把帧率放在首位。下面的图片来自内置面板，使用同一组模拟数据。

| 拼贴 · 硬件工作室 | 钴蓝回环 · 立体拼贴 | 曜石双擎 · 经典仪表 | 暮光湖畔 · 静夜 |
| :---: | :---: | :---: | :---: |
| <img src="docs/images/phone-studio.webp" width="168" alt="拼贴 · 硬件工作室"> | <img src="docs/images/phone-cobalt.webp" width="168" alt="钴蓝回环 · 立体拼贴"> | <img src="docs/images/phone-classic.webp" width="168" alt="曜石双擎 · 经典仪表"> | <img src="docs/images/phone-ambient.webp" width="168" alt="暮光湖畔 · 静夜"> |

**Flutter 和 macOS 各有两种风格。** 清新卡片用蓝绿纸飞机与紫粉负载曲线，柔光玻璃把蓝粉折光放在浅色仪表后。也可以选深色的跃迁和熔光。

| Flutter · 清新卡片 | Flutter · 跃迁 | macOS · 柔光玻璃 | macOS · 熔光 |
| :---: | :---: | :---: | :---: |
| <img src="docs/images/phone-petal.webp" width="168" alt="Flutter · 清新卡片"> | <img src="docs/images/phone-flutter.webp" width="168" alt="Flutter · 跃迁"> | <img src="docs/images/phone-opal.webp" width="168" alt="macOS · 柔光玻璃"> | <img src="docs/images/phone-glass.webp" width="168" alt="macOS · 熔光"> |

<details>
<summary>展开其余 10 套主题</summary>

| 花时 · Material | 云绸 · WinUI | 铅印时刻 · 数据周刊 | 红线疾驰 · 遥测 |
| :---: | :---: | :---: | :---: |
| <img src="docs/images/phone-material.webp" width="168" alt="花时 · Material"> | <img src="docs/images/phone-winui.webp" width="168" alt="云绸 · WinUI"> | <img src="docs/images/phone-editorial.webp" width="168" alt="铅印时刻 · 数据周刊"> | <img src="docs/images/phone-telemetry.webp" width="168" alt="红线疾驰 · 遥测"> |

| 冰之女皇 · 原神 | 三月七 · 崩坏：星穹铁道 | 空洞深潜 · 绝区零 |
| :---: | :---: | :---: |
| <img src="docs/images/game-genshin-portrait.webp" width="186" alt="冰之女皇 · 原神"> | <img src="docs/images/game-starrail-portrait.webp" width="186" alt="三月七 · 崩坏：星穹铁道"> | <img src="docs/images/game-zzz-portrait.webp" width="186" alt="空洞深潜 · 绝区零"> |

| 千岩牢固 · 原神 | 卡芙卡 · 崩坏：星穹铁道 | 六分街 · 绝区零 |
| :---: | :---: | :---: |
| <img src="docs/images/game-teyvat-portrait.webp" width="186" alt="千岩牢固 · 原神"> | <img src="docs/images/game-express-portrait.webp" width="186" alt="卡芙卡 · 崩坏：星穹铁道"> | <img src="docs/images/game-interknot-portrait.webp" width="186" alt="六分街 · 绝区零"> |

</details>

游戏主题包含《原神》的冰之女皇安娜丝塔夏与千岩牢固、《崩坏：星穹铁道》的三月七与卡芙卡、《绝区零》的空洞深潜与六分街。立绘保持静止，星光、票面反光和仪表独立变化。系统开启「减少动态效果」时，硬件读数继续更新。请保持 Android System WebView 为较新版本，缺少布局支持时使用兼容界面。

[六套游戏主题竖屏对比](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-Games-portrait.webp) · [六套游戏主题横屏对比](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-Games-landscape.webp)

## 安装与新增主题

18 套新版主题随应用安装，升级电脑和手机后可直接选择。以下为 **2.11.0 兼容版 CSS 主题包**，供喜欢旧布局或需要制作主题的用户使用。

**安装现成主题**

1. 下载主题 ZIP，在 Windows 打开「设置与配对 → 面板外观 → 导入主题 ZIP」并选择文件。
2. 核对主题名称。同一 ID 已安装时，可确认更新或取消。导入后可预览横竖屏，再保存到已配对手机。手机下载完成后可以离线显示。
3. 2.10.0 用户可在「打开主题文件夹」中手动解压，使 `theme.json`、`theme.css` 和素材直接位于同一个主题子目录。

| 游戏 | 主题包一 | 主题包二 |
| --- | --- | --- |
| 原神 | [风起 · 元素罗盘](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-genshin.zip) | [圣遗物 · 千岩词条](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-teyvat.zip) |
| 崩坏：星穹铁道 | [光锥 · 银河时刻](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-starrail.zip) | [星穹铁道](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-express.zip) |
| 绝区零 | [街区 · 荧光终端](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-zzz.zip) | [六分街 · 深夜频道](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-interknot.zip) |

**制作自己的主题。** 仓库的 `theme/` 目录收录 15 个可独立安装的 CSS 示例。复制一套作为起点，同时修改文件夹名、清单 ID 和 CSS 选择器。添加素材时把文件名列入清单的 `assets`。从上一级压缩整个主题文件夹即可单独分发。更新同一套主题时沿用原 ID，解压覆盖后会同步到手机。[浏览全部主题与制作步骤](theme/) · [清单示例](themes/README.md#扩展主题包)

## 电脑端能做什么

**桌面概览 · 2.12.0**　以下截图使用示例数据。

![桌面概览显示手机连接状态和 CPU、GPU 读数，左侧可进入游戏会话回看](docs/images/desktop-overview-2.12.0.png)

- **看硬件和游戏帧率。** 查看 CPU、GPU、内存、显存、功耗、温度、风扇及网速。帧率采集跟随前台全屏游戏，提供显示 FPS、平均帧时间与滚动 30 秒 1% Low。硬件未提供的读数显示为 `—`。
- **让手机跟着电脑亮灭。** 默认随电脑开关机和睡眠。也可跟随 Windows 报告的显示器状态，在收到点亮通知后延迟 0–60 秒再亮屏。
- **坐在电脑前换主题。** 打开“设置与配对 → 面板外观”，点击预览图并保存，已配对手机会同步。也可以在手机上向上滑动进入设置，直接更换主题。
- **回看刚才的游戏表现。** 在 PC 概览的「游戏会话回看」开始记录，停止后可切换最近 5 次会话，另外保留 1 次。点击曲线可以定位到对应的 FPS、帧时间、1% Low、GPU 负载和温度。

**面板外观**　点选主题后可预览、收藏或保存到已配对手机。

![电脑端面板外观里的主题卡片，包含 Flutter 和 macOS 各两套](docs/images/desktop-themes-2.12.0.png)

**游戏会话回看**　点击曲线查看同一时刻的帧率和显卡状态。

![游戏会话记录中的历史曲线与选中时刻的各项读数](docs/images/desktop-session-2.12.0.png)

## 开始使用

1. 在 Windows 安装对应版本的 x64 MSI，从开始菜单打开「PanelDeck 曜屏」。启动助手会检查所需的 .NET 10 运行时。
2. 在手机安装配套的 Android APK，首次启动选择连接曜屏电脑。两端接入同一可信局域网，在电脑「设置与配对 → 连接与配对」允许局域网连接，选择手机可达的地址并生成配对码。在手机扫码或输入地址和 8 位码，等待首条硬件读数。遇到问题时，在手机「面板连接」点击「诊断连接」。
3. 如需游戏 FPS 或更多硬件读数，在电脑概览中点击“授权完整读取”。也可在“采集与运行”启用登录后自动完整采集。

**建议两端一起升级到 2.13.2。** 从托盘退出旧 PC 版后运行 MSI，手机覆盖安装可保留配对和主题。如需更新自动完整采集副本，请在「采集与运行」勾选修复选项并保存，按提示确认 UAC。显示器联动位于「手机屏幕 → 熄屏依据」。

[电脑使用说明](desktop/README.md) · [手机权限与屏幕联动](docs/android.md) · [主题 HTML 编写指南](themes/README.md) · [本地构建](docs/development.md) · [AIDA64 兼容模式](docs/aida64-mode.md) · [第三方组件](desktop/THIRD-PARTY.md)
