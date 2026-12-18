# 构建与测试

所有命令从仓库根目录执行。源码和构建脚本入库；发行安装包放在 GitHub Releases，构建缓存、设备诊断、密钥和临时截图不入库。

## 环境与构建顺序

需要 Windows、.NET 10 SDK、JDK 17+、Android SDK，以及 x64 MSVC C++20 工具集和 Windows SDK。Android SDK 路径放在不提交的 `local.properties` 或环境变量中。

首先构建随包分发的 PresentMon DLL。将下面路径替换为本机实际版本：

```powershell
./desktop/build-presentmon.ps1 -MsvcRoot "C:/path/to/VC/Tools/MSVC/version" -SdkIncludeRoot "C:/path/to/Windows Kits/10/Include/version" -SdkLibRoot "C:/path/to/Windows Kits/10/Lib/version"
./desktop/build-desktop.ps1 -FrameworkDependent
./gradlew.bat assembleDebug
```

不传原生工具链参数时，脚本查找忽略提交的 `artifacts/native-tools/`；新克隆仓库不包含这些工具。DLL 产出、源码固定版本及适配见 [原生集成说明](../desktop/PanelDeck.PresentMon/README.md)。

| 产物 | 默认位置 |
| --- | --- |
| PC 精简版 | `artifacts/PanelDeck-Desktop-Lite/` |
| PC 自包含版 | `artifacts/PanelDeck-Desktop-<项目版本>/` |
| Android Debug APK | `app/build/outputs/apk/debug/app-debug.apk` |

发布 Windows MSI 时，以干净目录作为发布目录，再运行下面的命令。WiX 3.14 的 `bin` 目录需包含 heat、candle、light 和 WixUIExtension。安装包包含开始菜单入口，沿用启动助手的运行时检查。

```powershell
./desktop/build-desktop.ps1 -FrameworkDependent -OutputDirectory artifacts/publish-windows
./desktop/build-installer.ps1 -WixBin C:/tools/wix314 -PublishDirectory artifacts/publish-windows -OutputDirectory artifacts/release
```

Android 发行包运行 `./gradlew.bat assembleRelease`，使用 Android SDK 的 `apksigner` 签名，并与上一版 APK 的签名证书 SHA-256 比对后发布。

省略 `-FrameworkDependent` 可生成附带 .NET 运行时的自包含包。`-OutputDirectory` 可指定独立输出目录，避免覆盖运行中的版本。`-IncludeDriver` 可额外打包 PawnIO 安装程序。运行包与源码分开放置，更新前应从托盘完整退出旧程序。

## 交付前复查安装包

在 Windows 上用 PowerShell 7 运行下列命令，把路径换成本地构建产物。选用上一个已交付的 APK，保留原文件作为升级基准。输出目录必须是新目录，验证过程只在其中展开本地 MSI 并运行隐藏窗口检查，不会替换现有安装或连接手机。

```powershell
$packages = @{
    Apk = "artifacts/release/PanelDeck-Android-2.13.2.apk"
    PreviousApk = "artifacts/previous/PanelDeck-Android-2.13.1.apk"
    BuildTools = "$env:LOCALAPPDATA/Android/Sdk/build-tools/36.0.0"
    Msi = "artifacts/release/PanelDeck-PC-2.13.2-x64.msi"
    PublishDirectory = "artifacts/publish-windows"
    OutputDirectory = "artifacts/verify-2.13.2"
}
./desktop/test-release.ps1 @packages
```

检查项目包括 APK 包名、签名连续性、版本号递增、非调试标记、压缩包对齐、手机与电脑的版本一致性、MSI 展开清单和每个文件的 SHA-256、源码与两个安装包中全部嵌套资源和 18 张缩略图的路径与 SHA-256、Windows 隐藏窗口布局。通过后输出 `SHA256SUMS.txt`，可保留该文件和 `ui/runtime-checks.txt`，清理展开目录。另用测试机保留数据覆盖安装，检查原配对、主题、首次读数和切回前台。

当前本地升级沿用已有证书。请将签名私钥及其备份与源码和安装包分开保存，报告、日志和自动化输入均无需包含私钥。计划更换签名时，先在独立设备验证旧版到新版的升级与数据保留路径。若计划建立独立发行渠道，可使用单独包名并提供重新配对和迁移说明。签名不匹配时停止覆盖安装，保留原有应用数据。

## 验证入口

根据修改范围运行相关检查，不必为纯文档修改重新安装应用：

```powershell
dotnet run --project desktop/PanelDeck.Tests -c Release
dotnet run --project desktop/PanelDeck.WindowsTests -c Release
./desktop/build-presentmon.ps1 -TestOnly
./gradlew.bat assembleDebug lintDebug
./desktop/test-android-policy.ps1
node desktop/sync-theme-catalog.cjs
node desktop/test-panel.cjs
node desktop/test-panel-themes.cjs
node desktop/test-instruments.cjs
node desktop/render-panel.cjs
node desktop/test-panel-preview.cjs
node desktop/test-panel-screenshots.cjs
```

原生测试使用与构建相同的工具链路径参数。浏览器渲染和预览检查需要 Node.js、Playwright 与 Microsoft Edge；Playwright 必须能被 Node 解析。`test-instruments.cjs` 通过正式的 `PanelDeck` 接口验证 18 套内置主题、两种横屏精简视图和图表数据。它还模拟 K90 Pro Max 的两个横屏方向和竖屏，在内置、兼容和支持横屏的外置主题上检查画布尺寸、圆角与镜头范围内的可见文字，并在镜头周围采样像素来检查高对比度线条。`render-panel.cjs` 模拟旧版 WebView，回归兼容布局。渲染报告位于 `artifacts/theme-layout/`，使用本地合成数据。用 `PREVIEW_BROWSER` 指定 Edge 或 Chromium 的可执行文件路径。

修改内置主题后运行 `node docs/next/render.cjs --app-images`，将内置面板的横竖屏图像写入文档并刷新两个应用共用的缩略图。运行 `node docs/next/portable.cjs` 和 `node docs/next/check.cjs` 导出并验证[离线预览](next/README.md)。

扩展主题的安卓端到端测试使用 Android 模拟器和临时局域网服务。用 `./gradlew.bat -PthemePackTest=true assembleDebugAndroidTest` 构建测试 APK，安装对应应用及测试 APK 后执行 `adb shell am instrument -w com.paneldeck.aida.test/com.paneldeck.aida.ThemePackInstrumentation`。

### 慢请求、亮灭屏与诊断

只在隔离模拟器上运行此用例。测试会临时改写模拟器应用的配对信息和主题，并在结束时还原。模拟器保持默认的设备管理权限。先在独立终端运行回环服务，`--pulse-screen` 会在首个采样后第 600 到 2100 毫秒之间请求息屏。首个主题请求等待 3 秒后报错，首个状态请求等待 4 秒。`--reject-cobalt-once` 会模拟旧电脑首次拒绝新主题，检验手机本地保留选择、后续电脑切换与新版电脑同步。

```powershell
New-Item -ItemType Directory -Path artifacts -Force | Out-Null
"on" | Set-Content artifacts/fixture-state.txt
dotnet run --project desktop/PanelDeck.PhoneTest -c Release -- (Resolve-Path artifacts/fixture-state.txt).Path --fail-theme-once --slow-feedback --pulse-screen --reject-cobalt-once
```

在第二个终端将 `$avd` 设为测试模拟器的序列号。确认未使用转发端口 19864。完成后关闭回环服务。

```powershell
if ($avd -notmatch '^emulator-\d+$') { throw '请选择隔离模拟器' }
./gradlew.bat -PthemeSyncTest=true assembleDebug assembleDebugAndroidTest
adb -s $avd install -r -t app/build/outputs/apk/debug/app-debug.apk
adb -s $avd install -r -t app/build/outputs/apk/androidTest/debug/app-debug-androidTest.apk
adb -s $avd reverse --no-rebind tcp:19864 tcp:19864
if ($LASTEXITCODE) { throw '测试端口不可用' }
try {
    adb -s $avd shell am instrument -w -e pulseScreen true -e rejectCobaltOnce true com.paneldeck.aida.test/com.paneldeck.aida.ThemeSyncInstrumentation
} finally {
    adb -s $avd reverse --remove tcp:19864
}
```

确认返回 PASS 以及 `offMs` 和 `onMs`，两者均为从应用首次观察到连接开始计时的经过时间。状态与主题回传阻塞期间仍应接收采样和亮灭指令。测试也覆盖保存中断、草稿取消、重连后同步、配对过期、地址错误、长周期采样和无可用值。

普通测试不会安装运行时、配置防火墙或请求 UAC。真机测试使用独立夹具与临时 ADB 转发，仅用于测试，不属于产品的日常连接方式。

Android 仪器测试结束后会停止被测试应用。需重新启动 `com.paneldeck.aida/.MainActivity`，必要时使用唤醒 action `com.paneldeck.aida.WAKE_PANEL`，并检查 `dumpsys activity service com.paneldeck.aida/.DesktopLinkService` 的连接和数据更新；仅启动命令成功不能证明已恢复面板。

## 截图与真机常驻测试

在安装了 Playwright 和 Edge 的 Windows 环境运行截图测试。可通过 `PANELDECK_BROWSER` 指定浏览器。脚本使用固定日期、合成数据与本地文件，不访问已配对电脑。覆盖 18 套主题的横竖屏，以及游戏和时钟的多种尺寸与连接状态。完整截图及差异见 `artifacts/screenshot-checks/`。只有确认视觉变更后才运行 `node desktop/test-panel-screenshots.cjs --update` 更新半尺寸参考图。浏览器和系统字体变化可能造成差异，更新基准前需查看原图。

在已配对手机上保持测试场景、亮度与供电方式稳定，分别运行以下只读脚本。两条命令的输出路径都必须是新文件。创建同名加 `.stop` 后缀的空文件可在下一个采样点结束。

```powershell
./desktop/measure-android-power.ps1 -Serial $serial -OutputFile artifacts/phone-power.csv -Minutes 480
./desktop/measure-android-render.ps1 -Serial $serial -OutputFile artifacts/phone-render.csv -Minutes 5
```

供电时的电量和电流反映电池净充放电变化，不能据此计算应用独立功耗。功耗脚本在电池读数达到 42 °C 时结束采样。绘制脚本读取本应用的帧时间戳并去重，统计实际读到的帧。详细记录与系统累计计数的采样范围可能不同。测试不会清空计数、改变系统设置或开启额外唤醒锁。

## 发布与验收

发布前确认两端版本、原生 DLL、第三方许可证及完整包内容一致，安装包随 Release 提供 SHA-256 校验文件。不要把配对令牌、设备配置或签名私钥放入仓库。
