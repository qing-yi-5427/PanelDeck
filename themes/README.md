# 主题 HTML 编写指南

内置主题共用 [index.html](index.html)。调换模块、编辑读数或调整语义标签时，改这份 HTML；只调整某一套的颜色、间距或排列时，在对应主题的 CSS 选择器内修改。电脑预览和 Android WebView 都使用本目录的源码。

「千岩词条」「星穹铁道」「深夜频道」各有横竖屏布局，使用的官方物品图标、雷属性图标与字标随应用一起打包。打开[游戏主题预览](../docs/game-themes.html)可离线对比全部六套游戏主题的横竖屏布局和示例读数。

## 找到要改的文件

| 文件 | 用途 |
| --- | --- |
| [index.html](index.html) | 面板正文，包含时钟、FPS、CPU、GPU、内存和网速 |
| [panel.css](panel.css) | 基础画布、共享组件，以及 `classic`、`material`、`winui`、`flutter`、`glass` 五套配色 |
| [layout-editorial.css](layout-editorial.css)、[layout-ambient.css](layout-ambient.css)、[layout-telemetry.css](layout-telemetry.css)、[layout-studio.css](layout-studio.css) | 纸页、静夜、遥测、拼贴的独立布局与横屏规则 |
| [network.css](network.css) | 网速、显示 FPS、帧时间与 1% Low 的布局 |
| [panel.js](panel.js) | 主题切换、屏幕缩放、时钟、数据更新与离线状态 |
| [preview.html](preview.html) | PC 预览外框，内嵌同一份面板正文 |

## 修改一套已有主题

例如，要让“纸页”的 GPU 强调色变深，可在 `layout-editorial.css` 已有的主题规则内修改 `--gpu`。选择器限定在该主题下，其他主题继续使用自己的颜色。

```css
body[data-theme="editorial"] {
  --gpu: #315c81;
}
```

编辑 HTML 时，保留 `main#panel` 和脚本按 ID 查找的元素，包括 `clock`、`cpu-name`、`gpu-ring` 和 `freshness`。同一读数要在多个位置显示时，可以重复使用 `data-key`；每个 HTML `id` 在页面中必须唯一。下面是已有 GPU 功耗字段的写法，适合放在标有“GPU 功耗”的区域中。

```html
<div class="reading">
  <strong data-key="gpuPower" data-decimals="1">—</strong><small>W</small>
</div>
```

`data-key` 对应桌面快照 `metrics` 的键。`data-decimals="1"` 将 12 显示为 12.0；缺失值显示 `—`，实际的零保留为 0.0。使用 `.reading` 将数值和单位保持在同一基线。网速要同时保留 `data-format="rate"`、`data-unit` 与对应单位元素的 ID，脚本会一起换算数值和单位。

## 本地预览

1. 直接用浏览器打开本目录的 `index.html`，在地址末尾加 `#theme=editorial` 可查看“纸页”。本地文件使用系统时钟，尚未收到的硬件数据会显示占位符。
2. 在该页面的开发者工具控制台运行下面的示例。GPU 功耗应显示 **12.0 W**。执行 `PanelDeck.offline()` 可检查断连提示。
3. 运行 PC 端后，在“设置 → 面板外观”使用预览。也可访问本机监听地址的 `/preview?theme=editorial&orientation=landscape` 查看横屏和真实读数。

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

主题 ID 使用小写英文字母开头，其余可用小写字母、数字和连字符，最多 40 个字符，且与内置主题和其他主题互异。将图片或字体放在同一目录，把文件名列入 `assets`，再从 CSS 用相对路径引用，例如 `url("flower.webp")`。样式作用于现有的时钟和硬件读数元素。需要横屏重排时，将 `landscape` 设为 `true`，用 `body.landscape[data-theme="slate"]` 编写横屏规则。竖屏画布宽 1200 像素，独立横屏画布宽 2000 像素。

可用的资源格式包括 PNG、JPEG、WebP、GIF、AVIF、WOFF 和 WOFF2。文件名使用英文字母、数字、下划线或连字符，扩展名前最多 64 个字符，首字符为字母或数字。CSS 最大 1 MiB，每项资源最大 12 MiB，每包最多 24 项资源、合计 32 MiB。程序一次可载入最多 64 个扩展主题、合计 96 MiB。

## 验证

从仓库根目录执行前两条命令检查数据和主题切换。后两条使用 Playwright 与 Microsoft Edge，检查实际布局和 PC 预览。构建两端的命令见[开发说明](../docs/development.md)。

```powershell
node desktop/test-panel.cjs
node desktop/test-panel-themes.cjs
node desktop/render-panel.cjs
node desktop/test-panel-preview.cjs
```
