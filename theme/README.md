# 兼容版 CSS 主题包

这里的 15 个 `pd-*` 主题使用外部样式包接口。2.12.1 的 18 套新版主题已经内置，无需另行导入。已导入并支持横屏的 10 套兼容包可直接使用新版的全宽布局，保留原有文件即可。查看[新版主题与预览](../docs/next/README.md)。

每个子文件夹都是一个完整的 PanelDeck 主题包。在 Windows 的「设置与配对 → 面板外观 → 导入主题 ZIP」选取下载的压缩包，导入后即可预览横屏和竖屏效果。同 ID 更新会先显示替换确认。也可以用「打开主题文件夹」手动复制整个 `pd-*` 子文件夹。保存所选主题后，已配对的 Android 会下载并缓存该主题。

| 主题 | 布局 | 源文件 | 下载 |
| --- | --- | --- | --- |
| 风起 · 元素罗盘 | 横竖屏独立布局 | [pd-genshin](pd-genshin/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-genshin.zip) |
| 圣遗物 · 千岩词条 | 横竖屏独立布局 | [pd-teyvat](pd-teyvat/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-teyvat.zip) |
| 光锥 · 银河时刻 | 横竖屏独立布局 | [pd-starrail](pd-starrail/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-starrail.zip) |
| 星穹铁道 | 横竖屏独立布局 | [pd-express](pd-express/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-express.zip) |
| 街区 · 荧光终端 | 横竖屏独立布局 | [pd-zzz](pd-zzz/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-zzz.zip) |
| 六分街 · 深夜频道 | 横竖屏独立布局 | [pd-interknot](pd-interknot/) | [独立 ZIP](https://github.com/qing-yi-5427/PanelDeck/releases/download/v2.11.0/PanelDeck-Theme-pd-interknot.zip) |
| 经典 · 仪表盘 | 竖屏布局，横屏等比居中 | [pd-classic](pd-classic/) | 复制源文件夹 |
| Material · 安卓 | 竖屏布局，横屏等比居中 | [pd-material](pd-material/) | 复制源文件夹 |
| WinUI · 微软 | 竖屏布局，横屏等比居中 | [pd-winui](pd-winui/) | 复制源文件夹 |
| Flutter · 清新卡片 | 竖屏布局，横屏等比居中 | [pd-flutter](pd-flutter/) | 复制源文件夹 |
| macOS · 玻璃质感 | 竖屏布局，横屏等比居中 | [pd-glass](pd-glass/) | 复制源文件夹 |
| 纸页 · 数据周刊 | 横竖屏独立布局 | [pd-editorial](pd-editorial/) | 复制源文件夹 |
| 静夜 · 桌面时钟 | 横竖屏独立布局 | [pd-ambient](pd-ambient/) | 复制源文件夹 |
| 遥测 · 性能座舱 | 横竖屏独立布局 | [pd-telemetry](pd-telemetry/) | 复制源文件夹 |
| 拼贴 · 硬件工作室 | 横竖屏独立布局 | [pd-studio](pd-studio/) | 复制源文件夹 |

## 制作和分发

1. 复制一个与目标布局接近的主题包。将文件夹和 `theme.json` 中的 `id` 改成同一个新 ID，并在 `theme.css` 中同步替换 `data-theme` 选择器使用的 ID。
2. 在清单中填写名称、说明和横屏选项。图片或字体直接放入主题包文件夹，将文件名列入 `assets`，并在 CSS 里用相对路径引用。
3. 在 Windows 的主题文件夹中试用，分别检查横屏和竖屏。打包时从上一级压缩整个主题文件夹。例如，当前目录含有 `my-theme/` 时，在 PowerShell 运行 `Compress-Archive -Path .\my-theme -DestinationPath .\my-theme.zip`。ZIP 内的第一层应为 `my-theme/`，下一层才是 `theme.json` 和 `theme.css`。

更新已分发的主题时保留原 ID，接收方解压覆盖同名文件夹即可同步新版。[清单示例、资源格式与大小限制](../themes/README.md#扩展主题包)
