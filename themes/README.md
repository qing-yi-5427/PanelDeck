# 主题 HTML 编写指南

Windows 预览和 Android WebView 从同一份 [index.html](index.html) 启动。新版内置主题与[离线预览](../docs/next/README.md)共用 [skins](skins/) 里的模板与样式。打开[游戏主题预览](../docs/game-themes.html)可离线对比六套游戏主题。

## 文件分工

| 文件 | 用途 |
| --- | --- |
| [panel.js](panel.js) | 接收采样、格式化数值与网速、检测过期、同步主题和布局 |
| [instruments.js](instruments.js) | 连接业务读数与内置视图，按时间戳去重，维护 49 个采样点的历史，失效时清空 |
| [deck.js](deck.js)、[deck.css](deck.css) | 主题注册、横竖屏切换、时钟、表盘、折线与柱状图 |
| [companion.css](companion.css) | 内置主题、外置主题包及专注模式共用的键鼠电量、Codex 用量、个人重置和全局预测布局 |
| [skins/collage.js](skins/collage.js) | 拼贴 · 硬件工作室 |
| [skins/petal.js](skins/petal.js)、[skins/opal.js](skins/opal.js) | Flutter 清新卡片和 macOS 柔光玻璃 |
| [skins/atelier.js](skins/atelier.js) | 暮光湖畔、铅印时刻、钴蓝回环、横屏时钟和游戏布局 |
| [skins/performance.js](skins/performance.js) | 曜石双擎、红线疾驰、空洞深潜、六分街 |
| [skins/prism.js](skins/prism.js) | 花时、云绸、跃迁、熔光 |
| [skins/celestial.js](skins/celestial.js)、[skins/rail.js](skins/rail.js) | 原神与崩坏：星穹铁道 |
| [fonts.css](fonts.css)、[assets](assets/) | 本地字体、插图、图像来源和字体许可 |
| [preview.html](preview.html) | PC 预览外框，内嵌同一份面板正文 |

## 修改一套已有主题

比如要调整「拼贴」的显卡主卡，改 [collage.css](skins/collage.css) 内的 `.studio .collage` 规则。需要调换读数位置时，改同名的 JS 模板。模板调用 `v('gpuPower')` 可创建标有 `data-k="gpuPower"` 的节点，`line('gpuPower')` 会绘制真实采样趋势。缺失值显示 `—`，读数恢复后从新样本重新绘线。用户设备名称、传感器来源与读数都作为纯文本填入。

内置仪表在 `#instruments` 的 Shadow DOM 内显示。可在浏览器开发者工具中展开查看。横屏布局用 `.wide`，竖屏用 `.tall`。若要新增一组内置脚本、字体或图片，还需更新 [Windows 预览静态文件清单](../desktop/PanelDeck.Desktop/LanServer.cs)、[打包清单](../desktop/PanelAssets.props)和离线预览的 [panel.html](../docs/next/panel.html)。

## 兼容布局与外置 CSS

外置主题包和缺少 CSS 容器查询等能力的 WebView 使用主文档里的兼容布局。`panel.css` 和 `network.css` 负责基础仪表，`layout-*.css`、`game-*.css` 提供其他内置样式，`focus.css` 提供两种横屏精简布局。外置主题使用清单声明的样式与静态资源，不加载外部脚本。

编辑 HTML 时，保留 `main#panel` 和脚本按 ID 查找的元素，包括 `clock`、`cpu-name`、`gpu-ring` 和 `freshness`。同一读数要在多个位置显示时，可以重复使用 `data-key`；每个 HTML `id` 在页面中必须唯一。下面是已有 GPU 功耗字段的写法，适合放在标有“GPU 功耗”的区域中。

```html
<div class="reading">
  <strong data-key="gpuPower" data-decimals="1">—</strong><small>W</small>
</div>
```

`data-key` 对应桌面快照 `metrics` 的键。`data-decimals="1"` 将 12 显示为 12.0；缺失值显示 `—`，实际的零保留为 0.0。使用 `.reading` 将数值和单位保持在同一基线。网速要同时保留 `data-format="rate"`、`data-unit` 与对应单位元素的 ID，脚本会一起换算数值和单位。

## 本地预览

1. 直接用浏览器打开本目录的 `index.html`，在地址末尾加 `#theme=editorial` 可查看「铅印时刻」。本地文件使用系统时钟，尚未收到的硬件数据会显示占位符。
2. 在该页面的开发者工具控制台运行下面的示例。GPU 功耗应显示 **12.0 W**。执行 `PanelDeck.offline()` 可检查断连提示。
3. 运行 PC 端后，在“设置 → 面板外观”使用预览。也可访问本机监听地址的 `/preview?theme=editorial&orientation=landscape` 查看横屏和真实读数。

内置主题的名称、说明、顺序和仪表布局标记集中在 [theme-catalog.json](../desktop/theme-catalog.json)。修改后运行 `node desktop/sync-theme-catalog.cjs --write` 更新两端代码。手机的横屏「完整仪表」会使用当前主题，另外两种布局使用共享的高对比度样式。

电脑的 `/api/themes` 支持条件请求。未变更时返回 HTTP 304。更新时，各文件的 SHA-256 摘要用于复用同一主题的旧图片和字体。手机在配对电脑对应的私有目录内校验文件，完整下载后才替换目录清单。常驻连接每 30 秒检查目录变化，约每 10 分钟重新校验文件。旧电脑未提供摘要时沿用按版本缓存的行为。

```js
PanelDeck.update({
  cpu: "示例 CPU", gpu: "示例 GPU",
  screen: { reason: "本地预览" },
  sampleAgeMs: 0,
  metrics: { gpuPower: { value: 12, source: "示例传感器" } }
});
```

## 扩展主题包

从 2.10.0 开始，可在 Windows 的“设置与配对 → 面板外观”打开主题文件夹。每个主题使用独立子目录，目录名和清单的 `id` 一致。下面的例子使用 `%LOCALAPPDATA%\PanelDeck\themes\slate\`。

**theme.json**

```json
{
  "id": "slate",
  "name": "石青",
  "description": "深青底色搭配浅青色 GPU 读数。",
  "landscape": false,
  "assets": []
}
```

**theme.css**

```css
body[data-theme="slate"] {
  --bg: #102226;
  --surface: #183137;
  --text: #f2f8f7;
  --gpu: #76dfcf;
}
```

将这两个 UTF-8 文件放在同一目录，重新打开面板外观即可预览和保存。已配对的 Android 手机连接后会下载主题，之后可离线显示。沿用相同 ID 修改样式或替换资源，程序会按内容识别更新。删除整个主题目录后，两端在下次刷新时移除该选项。

主题 ID 使用小写英文字母开头，其余可用小写字母、数字和连字符，最多 40 个字符，且与内置主题和其他主题互异。将图片或字体放在同一目录，把文件名列入 `assets`，再从 CSS 用相对路径引用，例如 `url("flower.webp")`。样式作用于现有的时钟和硬件读数元素。需要横屏重排时，将 `landscape` 设为 `true`，用 `body.landscape[data-theme="slate"]` 编写横屏规则。外置主题的竖屏画布最小宽度为 1296 像素，最小高度为 2750 像素。横屏画布按窗口比例伸展，最小宽度为 2500 像素，最小高度为 1300 像素。页脚行请使用 `var(--footer-height)`，给网速、外设和额度留出空间。建议用百分比、弹性列或网格分配多出的宽度。

Android 向本地面板提供窗口尺寸、圆角半径和镜头区域。屏幕有圆角或侧边镜头时，横屏的 `#panel[data-edges]`（内置仪表为 `#screen[data-edges]`）会设置画布坐标下的 CSS 长度。`--edge-tl`、`--edge-tr`、`--edge-br`、`--edge-bl` 从左上角起顺时针给出首尾文字行的水平安全距离。`--hole-left` 和 `--hole-right` 用于与镜头同高的内容。横屏的 `data-camera` 标出 left、right 或 both。竖屏的 `[data-top-cutout]` 提供 `--hole-top`。背景可以铺满，文字、卡片边框、刻度和装饰线要一起避开镜头。没有屏幕形状信息时沿用常规排版。

可用的资源格式包括 PNG、JPEG、WebP、GIF、AVIF、WOFF 和 WOFF2。文件名使用英文字母、数字、下划线或连字符，扩展名前最多 64 个字符，首字符为字母或数字。CSS 最大 1 MiB，每项资源最大 12 MiB，每包最多 24 项资源、合计 32 MiB。程序一次可载入最多 64 个扩展主题、合计 96 MiB。

## 验证

从仓库根目录执行前两条命令检查数据和主题切换。后四条使用 Playwright 与 Chromium 或 Microsoft Edge，检查内置仪表、兼容布局、PC 预览和基线截图。构建两端的命令见[开发说明](../docs/development.md)。

```powershell
node desktop/test-panel.cjs
node desktop/test-panel-themes.cjs
node desktop/test-instruments.cjs
node desktop/render-panel.cjs
node desktop/test-panel-preview.cjs
node desktop/test-panel-screenshots.cjs
```
