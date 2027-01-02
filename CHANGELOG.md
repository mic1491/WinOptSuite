# Changelog

All notable changes to **WinOptSuite** (by **Matt@it診療室**) are documented in this file.

## [v3.1.1] - 2027-01-02 — Health Bar Tofu-Box Fix & Vector Status Indicator
### Fixed
- **Eliminated `□□` Tofu Squares on the Health Score Bar**: Replaced the non-BMP UTF-16 surrogate emoji (`🩺`, U+1FA7A — rendered by WinForms GDI+ as two missing-glyph squares on Windows) with a crisp, font-independent anti-aliased glowing status indicator (`IosStatusDot`) that dynamically matches the health score color (Green / Blue / Orange / Red).
- **Preventive Font Compatibility Cleanup**: Replaced `⏹` (U+23F9) with `■` (U+25A0) and `✨` (U+2728) with `★` (U+2605) across all 3 locales (`zh-TW`, `en-US`, `ja-JP`) and added an automated regression test (`AllLocales_ContainNoNonBmpSurrogateEmojis`) to ensure zero non-BMP surrogate emojis can ever re-enter WinForms UI strings.

## [v3.1.0] - 2027-01-02 — Flagship Liquid Glass Aesthetics & Practicality Suite
### Changed / UI Aesthetics Overhaul
- **Zero Legacy `GroupBox` Across All 9 Pages**: Replaced every WinForms `GroupBox` across Overview, Live Monitor, Maintenance Tools, IT Clinic, Startup, AppX, and History with custom rounded Liquid Glass `IosSectionCard` containers.
- **60-30-10 Color Harmony**: Unified all toolbars to a single Primary Blue action button + Translucent Glass neutral buttons + Soft Red danger buttons, eliminating noisy rainbow button bars.
- **Native `Segoe Fluent Icons` / `Segoe MDL2 Assets` Vector Navigation**: Left sidebar buttons now render crisp monochrome Windows 10/11 vector glyphs (zero extra binary size) with clean automatic fallback.
- **Modern iOS Controls & Cleaner Lists**: Replaced standard Windows `ProgressBar` and `CheckBox` with custom rounded gradient `IosProgressBar` (heat-colored & indeterminate marquee) and pill `IosToggleSwitch`; removed harsh `ListView` gridlines; converted Overview execution console into a **collapsible glass log drawer** (auto-expands on Apply/Preview).
### Added / Practicality Power Upgrades
- **System Health Score (0–100) & Diagnostic Findings (`SystemHealthScorer`)**: Live top-of-Overview health score strip evaluating RAM pressure, startup bloat, SSD TRIM, system drive free space, laptop hibernation safety, and 30-day BSOD/crash count with a copyable `ⓘ Health Details` dialog.
- **Quantified Before vs. After Optimization Summary (`OptimizationBeforeAfterReport`)**: Automatically captures RAM and system disk metrics before and after Apply, presenting a copyable Liquid Glass summary card with counts, memory delta, freed disk space, and restore batch ID.
- **Live Tweak State Column (`TweakStateInspector`)**: `⚡ Tweaks` now displays each item's real-time status (`✓ Active` / `○ Inactive` / `◐ Partial`) read directly from Windows Registry, Services, and HardwareProfile in the background.
- **Indeterminate Progress & One-Click Cancel**: Added animated `IosProgressBar` + `⏹ Cancel` button wired to `CancellationTokenSource` (with clean child-process termination) in both Maintenance Tools and IT Clinic.
- **IT Clinic Pro Field Tools**:
  - **Emergency Network Stack Reset** (`netsh winsock reset` + `int ip reset` + `ipconfig /flushdns /release /renew`).
  - **Winget One-Click Install Presets** (`Office Pack`, `Gaming Pack`, `Dev Pack`, adding Discord & Steam).
  - **One-Click Remote Diagnostic Bundle (`.zip`)**: Packages `HealthReport.html`, 30-day `CrashDiagnostics_30d.txt`, `SystemSummary.json`, and app `crash.log` into a single shareable `.zip` via native `System.IO.Compression`.

## [v3.0.1] - 2027-01-02 — Liquid Glass Rendering, zh-TW/ja-JP Restore & Stability Hotfix
### Fixed
- **Eliminated Black Corners on Translucent Glass Buttons (`IosControls.cs`)**: Replaced `g.Clear(Parent?.BackColor)` (which painted solid black whenever parent containers used `Color.Transparent`) with `GlassSidebarPanel.PaintParentBackdrop`, seamlessly rendering the exact parent gradient or card fill behind every translucent glass button.
- **Locale-Independent `powercfg`, `netsh` & `wevtutil` Parsing (`WindowsCliOutputParser`)**: Fixed snapshot capture on Traditional Chinese (`zh-TW`) and Japanese (`ja-JP`) Windows so reverting `powercfg` tweaks (Force-Hibernate, USB Suspend, PCIe ASPM, Sleep/Monitor timers) restores the exact original AC/DC indices; switched Health Report critical event queries to locale-independent `wevtutil /f:xml`.
- **Fixed Big5 / Shift-JIS Console Mojibake**: Removed forced `Encoding.UTF8` on Windows CLI stdout/stderr in `HiddenProcessRunner` and `WindowsMaintenanceService` (using OS OEM encoding for `powercfg`/`netsh`/`dism` and UTF-16LE for `sfc /scannow`).
- **Dark Mode Readability (`MainForm.cs` / `ThemeManager.cs`)**: Fixed hardcoded dark text in Startup & Backup History lists, refreshed all ListViews immediately on theme toggle, and added `glass_warning` dark-mode styling for the Admin relaunch button.
- **Glass Detail Dialog & Search UX**: Replaced `Form.AutoSize` + `Dock.Fill` with exact screen-clamped sizing + scroll container in `GlassDetailDialog`, added a native Win32 placeholder hint (`EM_SETCUEBANNER`) to the Tweaks search box, and added a scanning indicator to the top-right recommendation pill.
- **Stability & Networking (`Program.cs`)**: Explicitly enabled `TLS 1.2` on `.NET Framework 4.8` for GitHub Release checks and added global unhandled exception handlers writing crash reports to `%LocalAppData%\WinOptSuite\logs\crash.log`.

## [v3.0.0] - 2027-01-02 — Liquid Glass Minimalist Edition
### Changed / UI Redesign
- **Windows 11 Liquid Glass & Native DWM Acrylic**: Enabled native DWM Acrylic backdrop (`DWMWA_SYSTEMBACKDROP_TYPE`), rounded window corners (`DWMWA_WINDOW_CORNER_PREFERENCE`), frosted-glass sidebar (`GlassSidebarPanel`), specular-highlight glass cards (`IosCardPanel`), and translucent frosted-glass left menu & footer pills (`IosNavButton` / `IosButton`).
- **Minimalist Information Hierarchy (Big Titles + `ⓘ 詳細說明` Popups)**: Removed permanent text-heavy recommendation banners and multi-line card paragraphs; hardware cards, optimization mode cards, the top-right Smart Recommendation pill (`✨ 推薦：... ⓘ`), and tweak rows now display clean big titles with short 1-line subtitles, and open a frosted-glass detail dialog (`GlassDetailDialog`) on demand.
### Added
- **Tweaks Search & Category Filter**: Added instant keyword search, category filter dropdown, `ⓘ 詳細說明` button, and double-click detail popup in `⚡ 進階項目`, making it effortless to find any of the 55+ optimizations (such as `筆電強制改用休眠・停用睡眠`).
- **Quick Force-Hibernate Shortcut**: Added a one-click `強制休眠・停用睡眠` shortcut button right beside `睡眠健檢報告 (SleepStudy)` in **IT Clinic -> Crash Diag / Unlock / Hosts**.

## [v2.0.2] - 2027-01-01 — Laptop Force-Hibernate & SleepStudy Diagnostics
### Added
- **Laptop Force-Hibernate & Disable Sleep (`pwr_laptop_force_hibernate_disable_sleep`)**: Optional laptop-only, 100% reversible tweak that cures Modern Standby (S0) battery drain, overheating, and wake black-screens — enables Hibernation, routes Lid Close / Power Button / Sleep Button / idle timeouts to Hibernate, disables Sleep idle timeout (`0`), and hides Sleep from the Start Menu. Full original AC/DC and Start Menu state is backed up for one-click restore.
- **One-Click SleepStudy Diagnostic Report**: Added a **SleepStudy** button inside **IT Clinic -> Crash Diag / Unlock / Hosts** that inspects supported sleep states (`powercfg /a`), lists active wake blockers (`powercfg /requests`), and generates + opens Microsoft's official `powercfg /sleepstudy` HTML report.
### Fixed
- Eliminated the remaining 4 `.NET Framework 4.8` nullability compiler warnings in `WinOptSuite.Core` (now 0 warnings / 0 errors across both `net8.0` and `net48`).

## [v2.0.1] - 2027-01-01 — Full-App Layout & High-DPI Clipping Fix
### Fixed
- **Button Text Clipping (`IosButton`)**: Overrode `GetPreferredSize` using GDI `TextRenderer.MeasureText` so Traditional Chinese, Japanese, and English pill buttons never clip characters with `...` at 100%–175% Windows DPI scaling.
- **Overview Cards & Mode Cards**: Replaced cramped fixed heights (`148px` / `154px` and hardcoded `17–23px` label heights) with generous `AutoSize` card labels, `182px` hardware grid, `206px` mode grid, and smooth `AutoScroll` so all 6 hardware cards and 4 mode cards are immediately visible without maximizing the window.
- **Dynamic Text Wrapping on Every Page**: Replaced hardcoded widths (`860px` on Tray cards, `920px` on Maintenance descriptions) and unconstrained banner labels with live `SizeChanged` wrapping across all 9 pages; Recommendation/CPU banners now display only on the Overview page so the other 8 pages gain ~100px of extra vertical space.
- **Monitor, Tools & IT Clinic Polish**: Upgraded Monitor and Tray cards to rounded `IosCardPanel` with `AutoSize` headers, enabled toolbar button wrapping across Startup / Appx / History / IT Clinic segmented tabs, and clamped initial window size (`1280×820`) safely to the monitor working area.

## [v2.0.0] - 2027-01-01 — Ultra-Light Native Edition (< 1 MB Instant Launch) + IT Clinic Pro
### Changed / Architecture
- **Migrated to Native .NET Framework 4.8 Single-File (`Costura.Fody`)**: Windows 10 & 11 include .NET Framework 4.8 out of the box — shrinking the standalone portable `.exe` from **72 MB down to ~0.9 MB (< 1 MB)** with **zero extraction delay and instant launch**, while keeping 100% of the iOS Split-View UI and features.
### Added
- **Windows 11 / AI / Enterprise Update Tweaks (100% Reversible)**:
  - Disable Windows 11 AI Recall snapshots (`DisableAIDataAnalysis=1`).
  - Show known file extensions in File Explorer (`HideFileExt=0`).
  - Disable Lock Screen ads & Spotlight tips.
  - Optional: Disable Aero Shake window minimize (`DisallowShaking=1`).
  - Optional: **Windows Update Enterprise Security Policy** — keeps security/quality updates active (4-day buffer) while deferring major feature upgrades by 365 days.
- **IT Clinic Pro Diagnostics & Recovery Tools**:
  - **BSOD & Crash Plain-Language Analyzer**: Scans the last 30 days of `Minidump` files and Windows System Event Log (`BugCheck 1001`, `Kernel-Power 41`, `WHEA-Logger 18/19`) with plain-language root-cause explanations.
  - **Multi-Node DNS Ping Benchmark**: Concurrently benchmarks HiNet (`168.95.1.1`), Cloudflare (`1.1.1.1`), Google (`8.8.8.8`), Quad9 (`9.9.9.9`), and OpenDNS (`208.67.222.222`) and recommends the fastest node.
  - **One-Click Wi-Fi XML Backup & Restore**: Exports all saved Wi-Fi profiles (including keys) via `netsh wlan export` and batch-imports them after a clean Windows reinstall.
  - **File Locksmith (Restart Manager)**: Detects which background processes lock stubborn undeletable files and safely terminates non-system lockers (core Windows processes protected).
  - **Hosts File Manager**: Built-in editor for `%SystemRoot%\System32\drivers\etc\hosts` with automatic `.winoptsuite.bak` backup and one-click restore.

## [v1.7.2] - 2027-01-01
### Improved
- **Smarter Hardware Auto-Recommendation**: Automatically detects discrete gaming GPUs (NVIDIA GeForce RTX/GTX, AMD Radeon RX, Intel Arc A/B series) paired with >= 16 GB RAM on desktops or gaming laptops and automatically selects **Esports Gaming (`電競效能版`)** mode while preferring the discrete GPU on the Overview GPU card.
- **Auto-Configuration Summary Banner**: Displays a localized 1-line summary right under the Overview recommendation banner explaining every hardware-driven default applied for the current PC (GPU esports tuning, laptop hibernation/touchpad protection, desktop power, RAM tier auto-clean, SSD TRIM vs HDD I/O reduction, dual-core trimming).

## [v1.7.1] - 2027-01-01
### Improved
- Enabled .NET 8 single-file compression (`EnableCompressionInSingleFile=true`) and stripped debug symbols (`DebugType=none`, `DebugSymbols=false`) in release builds, drastically reducing the standalone portable `.exe` size (from ~155 MB down to ~60–65 MB) with zero feature or compatibility loss.
- **Faster startup**: ReadyToRun (AOT-precompiled) app code, Tiered PGO, single-pass UI layout (`SuspendLayout`/`ResumeLayout`), hardware / startup-item / autostart scans now run concurrently, and the online update check is deferred 3 s so it never competes with the first paint.
- Trimmed unused framework satellite resource languages (keeps en / zh-Hant / ja).
### Fixed
- Lightweight (framework-dependent) build no longer requests single-file compression, which .NET only supports for self-contained publishing.

## [v1.7.0] - 2027-01-01 — iOS Style Split-View Sidebar Edition
### Changed / Improved
- **iOS / Apple HIG Split-View Redesign**: Replaced the legacy top tab bar with a sleek **232px left navigation sidebar** featuring rounded iOS active-blue navigation pills (`🏠 總覽與模式`, `⚡ 進階項目`, `📊 即時監控`, `🩺 IT 診療室`, `🛠 維護與網路`, `🚀 開機啟動項`, `🧹 預裝軟體`, `📌 系統匣常駐`, `⏪ 備份與復原`), a 1px hairline divider, and an Apple Settings-style right content header.
- **Rounded iOS Cards & Pill Controls**: Upgraded hardware summary cards, 4 optimization mode cards, action buttons, and IT Clinic's sub-navigation into anti-aliased rounded `IosCardPanel`, `IosButton`, and iOS Segmented Control bars — 100% native GDI+ with zero heavy third-party UI libraries.
- **Refined Apple Light & Dark Mode Palette**: Authentic iOS Light (`#F2F2F7` canvas / `#FFFFFF` cards / `#007AFF` accent) and iOS Dark (`#000000` canvas / `#1C1C1E` cards / `#0A84FF` accent) with native Windows 10/11 dark titlebar.

## [v1.6.0] - 2027-01-01 — Esports FPS, GPU & Low-Latency Network Edition
### Added
- **4th Optimization Mode — Esports Gaming（電競效能版 — 桌機／電競筆電）**: Hardware-aware esports tuning that maximizes 1% Low FPS stability and cuts input/network latency while strictly preserving gaming laptop hibernation and anti-cheat compatibility (no risky kernel hacks, no CPU core disabling).
- **GPU & Esports FPS Optimizations (100% Reversible)**:
  - **PCIe GPU MSI Interrupt Mode** (`MSISupported=1` for NVIDIA / AMD / Intel Display adapters) to reduce DPC latency spikes and micro-stutter.
  - **Hardware-Accelerated GPU Scheduling (HAGS)** (`HwSchMode=2`), **DirectX Windowed Game Optimizations (Flip Model)**, **Windows Game Mode ON**, **Esports MMCSS Gaming Priority** (`GPU Priority=8`, `Priority=6`, `Scheduling Category=High`, `SystemResponsiveness=10`), **PCIe ASPM Off (AC)**, and optional **Disable MPO** (`OverlayTestMode=5`) for dual-monitor flicker fixes.
  - One-click **GPU Shader Cache Cleanup** (`NVIDIA DXCache/GLCache`, `AMD DxCache`, `Intel ShaderCache`, `D3DSCache`) in IT Clinic -> Space Slimming.
- **Network Speed & Low-Ping Optimizations (100% Reversible)**:
  - **Disable Windows Network Throttling** (`NetworkThrottlingIndex=0xFFFFFFFF`), **TCP Receive Window Auto-Tuning** (`netsh int tcp set global autotuninglevel=normal`), **Disable Nagle's Algorithm** (`TcpAckFrequency=1`, `TCPNoDelay=1` on active NICs), and **Disable NIC Power Saving Sleep** (`PnPCapabilities`).

## [v1.5.0] - 2027-01-01 — IT Clinic Edition（IT 診療室全能版）
### Added
- **IT 診療室（IT Clinic）Tab** with 4 dedicated sub-tabs:
  1. **Health Report & Network**: One-click **HTML PC Health Report** (hardware, drives, SSD lifespan/temp, battery health, BSOD Minidumps, recent critical System Event Log entries), **Profile JSON Export / Import**, live **Ping** latency test, and saved **Wi-Fi password** viewer/copier.
  2. **Essential Apps (`winget`)**: Curated 14-app silent installer (7-Zip, Chrome, Firefox, LINE, VLC, PotPlayer, Notepad++, Everything, SumatraPDF, ShareX, LibreOffice, VS Code, Git, CrystalDiskInfo) plus one-click `winget upgrade --all`.
  3. **Driver Backup/Restore & User Folder Migration**: Native `DISM /export-driver` full 3rd-party driver backup, `pnputil /add-driver` restore, safe superseded old DriverStore cleanup (strictly protects Printers, SmartCards, Bluetooth, Network, Storage, and active drivers), and **Desktop / Documents / Pictures** one-click `robocopy` backup & safe relocation to another drive (copies & verifies first, preserves originals).
  4. **Space Slimming**: Fast C: Top-20 large folder scanner, `DISM /StartComponentCleanup` WinSxS slimming, and safe Chrome/Edge cache cleanup (never touches passwords or bookmarks).
- **Dark Mode**: Native Windows 10/11 dark titlebar (`DwmSetWindowAttribute`) and dark UI toggle in the top header.
- **Smart Tray Features**: Proactive hardware health alerts (C: < 10% free, SSD temp >= 65°C / life <= 20%, battery health <= 50%) and Fullscreen Game / Focus Mode (auto High Performance + pause auto memory clean while in fullscreen).
- **Unattended CLI Mode**: Supports `--apply <laptop8gb|desktop|safe> --silent [--dry-run]` and `--profile <file.json> --silent` for IT deployment scripts.
- **Winget Manifest Templates**: Added `packaging/winget/` manifests for `MattIT.WinOptSuite`.

## [v1.4.0] - 2027-01-01
### Added
- **In-App GitHub Auto-Updater**: Check `github.com/mic1491/WinOptSuite` Releases directly from the top header button (`檢查更新` / `Check Updates`) or the system-tray right-click menu (`檢查 GitHub 更新`).
- **Silent Startup Update Check**: Quietly checks for newer releases on startup (offline-safe, zero popups) and highlights the header button in green (`有新版 vX.Y.Z！`) when a newer version is available.
- **Automatic Variant Matching & SHA-256 Verification**: Automatically selects `WinOptSuite-win-x64-standalone.exe` or `WinOptSuite-win-x64-light.exe` to match the currently running binary, verifies HTTPS GitHub hosts, validates the downloaded file's **SHA-256** hash against `SHA256SUMS.txt`, and performs a zero-black-window silent self-replace & relaunch.

## [v1.3.1] - 2027-01-01
### Added
- Custom multi-resolution Windows application icon (`app.ico`) embedded in `WinOptSuite.exe` and main window.
- Version number (`v1.3.1`) and developer attribution (`Matt@it診療室`) displayed in window title, header, and assembly metadata.
- Complete GitHub open-source documentation: `LICENSE` (MIT), `README.md` / `README.en.md` / `README.ja.md`, `CHANGELOG.md`, `SECURITY.md`, and Issue templates.

### Improved
- Automatic process working-set trim (`EmptyWorkingSet` + optimized GC) when closing the main window to system tray, reducing idle residency RAM footprint.
- Cached `GPU Engine` performance counters for AMD / Intel integrated GPUs in the Live Monitor tab so non-NVIDIA GPU% samples accurately with minimal allocations.

## [v1.3.0] - 2027-01-01
### Added
- **Windows 11 Classic Full Right-Click Menu** tweak with full CLSID subkey-tree snapshot/delete revert and automatic File Explorer (`explorer.exe`) reload.
- **Driverless Live Monitor Tab**: CPU% / GHz / safe ACPI temp, RAM%, GPU% / VRAM (with official NVIDIA `nvml.dll` temp/clock/power), live network ↓/↑, disk R/W MB/s, logical drive free space, SSD remaining lifespan% / temp / power-on hours / errors (`MSFT_StorageReliabilityCounter`), and laptop battery health%.
- **Maintenance & Network Tools Tab**: One-click Windows Update cache reset, one-click DNS switcher (Cloudflare / Google / Quad9 / DHCP + flush), silent streaming `DISM /RestoreHealth` and `SFC /scannow`.
- Additional safe tweaks: Windows Update download bandwidth unthrottle, prevent Windows Update driver overwrites, disable NTFS last-access timestamp writes, desktop Power Throttling off, and optional desktop Ultimate Performance power plan.

## [v1.2.0] - 2027-01-01
### Added
- Live **CPU% + RAM%** system-tray monitoring using Win32 `GetSystemTimes` and `GlobalMemoryStatusEx`.
- 3 selectable tray display modes: Dual Side-by-Side Icons (CPU% + RAM%), Single Stacked Icon (CPU/RAM), and RAM% Only.
- Live CPU% meter in the Tray & Memory tab and tray context menu.

## [v1.1.0] - 2027-01-01
### Added
- Curated safe **Chris Titus WinUtil** optimizations tailored for Windows 10/11 desktop & laptop: Activity History off, Feedback/Tailored Experiences off, Delivery Optimization LAN-only, Wi-Fi Sense off, Storage Sense on, Win11 Widgets off & Taskbar End Task, Win10 News & Interests off, Explorer "This PC" & no sync ads, desktop mouse acceleration off, and WinUtil safe extra Manual services.
- Automated unit-test guardrail guaranteeing Print Spooler, Smart Card readers, Bluetooth, Windows Hello, Audio, Wi-Fi, Windows Update, and Defender services are never touched.

## [v1.0.0] - 2027-01-01
### Added
- Initial native C# (.NET 8 WinForms) release with live **zh-TW / ja-JP / en-US** localization.
- Hardware auto-detection (OS, CPU hybrid/AMD/legacy, RAM tiers, SSD/HDD + TRIM, laptop/desktop, GPU) and 3 optimization modes (8GB Laptop, Desktop Performance, Safe).
- Startup Items manager (`StartupApproved`), selective AppX bloatware remover, system-tray RAM% monitor/cleaner, System Restore Point + JSON snapshot per-item/batch revert, and automated Windows CI/Release workflow.
