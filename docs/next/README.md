# PanelDeck 手机主题预览

打开 [index.html](index.html) 或下载[2.13.2 离线单文件（可切换重置预告）](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.13.2/PanelDeck-Preview.html)。默认显示「拼贴 · 硬件工作室」。全部 18 套主题和两个横屏精简布局与正式面板共用同一份代码。预览使用模拟数据，不会读取电脑传感器、连接手机服务或改动当前安装。

- 手机随屏幕旋转切换布局。左右滑动切换主题，点画面放大，再点一次返回。左上角可展开主题库。
- 电脑可选并排、竖屏或横屏，预览 16∶9、19.5∶9 和 20∶9，也可选择「K90 Pro Max · 左孔」或「K90 Pro Max · 右孔」。这两项模拟 2608 × 1200 的横屏和 174 像素圆角，圆形标记模拟前置镜头，竖屏位于顶部居中。按实机 HyperOS 的 cut_out_center_y，中心距短边约 81 像素。模拟半径取系统挖孔区域宽度的一半（36 像素），实际镜头外径可能略有不同。左右方向键切换，空格暂停，F 放大，Esc 返回。
- 默认「仅周额度」不显示 5 小时窗口。切换到「周 + 5h」可预览双窗口，也可[直接打开](index.html#studio&dual)。真机按账户实际返回的窗口自动切换。
- 「部分缺失」隐藏 5 小时窗口，移除 GPU 温度和显存占用率，仍会显示显存使用量。卡芙卡的第二、第六枚星魂会熄灭。「已断开」会清空读数。
- 完整仪表显示 19 项传感器读数和时钟。横屏的「时钟优先」「游戏优先」是两种可独立预览的精简布局。三种布局均显示键鼠电量、Codex 剩余额度和个人重置时间，以及上次全局重置、距今时长和 24／48 小时重置概率。切换到「重置预告」可模拟显示预计时间及倒计时。

## 浅色和深色

| 风格 | 浅色 | 深色 |
| --- | --- | --- |
| Flutter | [清新卡片](index.html#petal) · 纸飞机与粉紫曲线 | [跃迁](index.html#flutter) · 斜体帧率与折纸飞鸟 |
| macOS | [柔光玻璃](index.html#opal) · 浅色玻璃和负载环 | [熔光](index.html#glass) · 暖紫流光和弧形刻度 |
| 拼贴 | [硬件工作室](index.html#studio) · 暖纸和深绿显卡主卡 | [钴蓝回环](index.html#cobalt) · 金属回环与黑白卡片 |

## 游戏主题

序号与「游戏」筛选页一致。主题 ID 保留 [程序目录](../../desktop/theme-catalog.json) 中的对应关系。角色立绘始终静止，仪表指针、星光、车票反光、通路和录像带卷轴独立播放。启用系统的减少动态效果设置后，仪表仍可更新数据。

| 游戏 | 入口 | 读数设计 |
| --- | --- | --- |
| 原神 | [冰之女皇](index.html#genshin) | 至冬与冰元素，冰蓝双表盘显示 CPU 和 GPU |
| 原神 | [千岩牢固](index.html#teyvat) | 勋绩之花物品页，主词条显示占用率，副词条显示温度、功耗、频率和转速 |
| 崩坏：星穹铁道 | [三月七](index.html#starrail) | 星轨通票显示帧率、帧时间和 1% Low |
| 崩坏：星穹铁道 | [卡芙卡](index.html#express&partial) | 六枚星魂分别对应 GPU 占用率、温度、转速、频率、功耗和显存占用率 |
| 绝区零 | [空洞深潜系统](index.html#zzz) | H.D.D. 电视墙突出帧率和帧率曲线 |
| 绝区零 | [六分街录像店](index.html#interknot) | Random Play 门店和两盘 VHS 录像带分别对应 CPU、GPU |

## 素材来源

- 冰之女皇使用《原神》[霜冕昭苏·安娜丝塔夏](https://ys.mihoyo.com/main/news/detail/167267) 的[官方角色介绍](https://www.hoyolab.com/article/47339559?reply=1)所附[竖幅立绘](https://upload-os-bbs.hoyolab.com/upload/2026/11/06/7d6aec0260562f07bd527fdaa4f56f63_3162148687500586184.jpg)。
- 勋绩之花图标沿用项目的 [千岩牢固](https://wiki.hoyolab.com/pc/genshin/entry/2064?lang=en-us) 素材。
- [三月七](https://fastcdn.hoyoverse.com/content-v2/hkrpg/124841/70f9cc3cb4d0c0deff2bdae077b389ff_1056449609531264267.png) 和[卡芙卡](https://webstatic.hoyoverse.com/upload/op-public/2022/04/11/d9ab700ee0713acf78eb04d930f5c3fc_4622587084501383915.png) 使用[《崩坏：星穹铁道》角色页](https://hsr.hoyoverse.com/en-us/character?catchSpider=1)立绘，雷属性图标和[星魂轮廓](https://wiki.hoyolab.com/pc/hsr/entry/791)沿用项目素材。
- 两个绝区零界面的电视墙、店面和录像带由 SVG 与 CSS 绘制，参考[六分街录像店](https://zenless.hoyoverse.com/zh-cn/news/112950)。[绝区零字标](https://zenless.hoyoverse.com/_nuxt/img/logo.1e072ee.png)沿用项目素材。
- 游戏角色、图标与标识归相应权利人所有。本项目为独立的硬件监控面板。应用随附[图像来源](../../themes/assets/ARTWORK.txt)和[字体许可](../../themes/assets/)，离线预览也内嵌这些说明。

## 重新生成与验证

在项目根目录运行。生成单文件只需要 Node.js。导出对照图和运行检查需要能加载 `playwright`，默认使用其 Chromium。也可用 `PREVIEW_BROWSER` 环境变量指定本机 Chromium 或 Edge 可执行文件。

```powershell
node docs/next/render.cjs
node docs/next/portable.cjs
node docs/next/check.cjs
```

导出器会更新画廊缩略图，并生成全部 18 套和 6 套游戏主题各自的横竖屏对照图。传入 `--app-images` 时会通过正式面板的数据接口输入同一组模拟读数，同时刷新程序内的 18 张缩略图和项目文档插图。可单独使用 `--android=截图目录` 读取本地已有的六组游戏主题截图，命名格式为 `genshin-portrait.png` 和 `genshin-landscape.png`。

导出文件和离线浏览器检查记录写入 `artifacts/PanelDeck-Theme-Preview/`。真机与模拟器的回归步骤见[构建与测试](../development.md)。
