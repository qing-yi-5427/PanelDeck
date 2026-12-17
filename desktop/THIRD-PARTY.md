# Third-party components

- HIDSharp 2.6.4 provides the HID transport for keyboard and mouse battery status. The original Apache 2.0 notice is included in `licenses/HidSharp-LICENSE.txt`.

- LibreHardwareMonitorLib 0.9.6 — MPL-2.0. Source at https://github.com/LibreHardwareMonitor/LibreHardwareMonitor (package commit 3d331e3370efb858411f19511373eff65a218701). Used unmodified. Includes its transitive NuGet dependencies; see the project's THIRD-PARTY-NOTICES.txt and the NuGet package metadata.
- .NET 10 / ASP.NET Core / Windows Forms — Microsoft, MIT. Includes Microsoft.Extensions.Hosting.WindowsServices for the optional hardware service. Runtime license and third-party notices are included in the self-contained output.
- PawnIO 2.2.0 — namazso. Optional unmodified signed installer from https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0 . Driver source and license: https://github.com/namazso/PawnIO . It is a separately installed dependency, not started as another monitoring application.

This repository does not include or redistribute AIDA64 binaries or its monitoring engine.

- QRCoder 1.8.0 generates Windows pairing codes. The MIT license is included in `licenses/QRCoder-LICENSE.txt`. [Source](https://github.com/Shane32/QRCoder)
- ZXing core 3.5.3 decodes pairing codes on Android. The APK includes its license in `META-INF/ZXing-LICENSE.txt`. [Source](https://github.com/zxing/zxing/tree/zxing-3.5.3)

The built-in panel uses Manrope, Anton, Barlow Condensed, Fraunces, IBM Plex Mono,
Space Grotesk and a Noto Serif SC subset. Each font's license is included under
`panel/assets/*-LICENSE.txt`. Static character illustrations, game icons and logos
belong to their respective rights holders. See `panel/assets/ARTWORK.txt` for
individual sources. PanelDeck is an independent hardware monitor.

- PresentMon 2.6.0 — Intel / NVIDIA, MIT. Pinned commit e13fce6acdb55a808fd8318175a56863e532d95f from https://github.com/GameTechDev/PresentMon . Collection/analysis sources and host-adapter changes are in third_party/PresentMon; built as the in-process PanelDeck.PresentMon.dll. License: licenses/PresentMon-LICENSE.txt.
