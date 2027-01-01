# WinOptSuite

[![Latest Release](https://img.shields.io/github/v/release/mic1491/WinOptSuite?style=flat-square&color=0ea5e9)](https://github.com/mic1491/WinOptSuite/releases/latest)
[![Build Status](https://img.shields.io/github/actions/workflow/status/mic1491/WinOptSuite/build.yml?style=flat-square)](https://github.com/mic1491/WinOptSuite/actions/workflows/build.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512bd4?style=flat-square)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-10b981?style=flat-square)](LICENSE)

**Language**: [繁體中文](README.md) | [日本語](README.ja.md) | **English**  
**Developer**: **Matt@it診療室**

Native Windows 10 / 11 C# (.NET 8 WinForms) hardware-aware system optimizer, driverless live hardware monitor, and zero-console system-tray CPU% / RAM% cleaner with live **zh-TW / ja-JP / en-US** localization.

---

## Download

Grab the latest binaries from **[GitHub Releases](https://github.com/mic1491/WinOptSuite/releases/latest)**:
- **`WinOptSuite-win-x64-standalone.exe`** (~155 MB): Portable self-contained build (includes .NET 8 Desktop Runtime).
- **`WinOptSuite-win-x64-light.exe`** (~960 KB): Lightweight build (requires .NET 8 Desktop Runtime).
- **`SHA256SUMS.txt`**: Verify integrity via PowerShell `Get-FileHash <file> -Algorithm SHA256`.

---

## Highlights

- **Hardware-Aware Auto-Rules**:
  - **CPU Protection**: Never alters Core Parking or disables cores on Intel 12th–14th/Core Ultra hybrid or AMD multi-core CPUs; aggressively trims background load on legacy dual-core or ≤8 GB RAM PCs.
  - **SSD vs HDD**: Keeps Windows Search index & SysMain on SSDs (verifies TRIM); sets them to Manual on HDDs to stop disk thrashing.
  - **Laptop vs Desktop**: Keeps hibernation enabled on laptops (AC High Performance / Battery Balanced); reclaims `hiberfil.sys`, disables USB selective suspend, and configures independent display/sleep timers on desktops.
- **Safe Chris Titus WinUtil Tweaks (100% Reversible)**:
  - Windows 11 classic full right-click menu (clean CLSID tree deletion + automatic Explorer reload on apply/revert), Taskbar "End Task", Widgets/News off, Activity History/Telemetry/Game DVR/Copilot/Consumer Ads off, Windows Update bandwidth unthrottle (LAN-only P2P), exclude GPU driver overwrites, disable NTFS last-access writes.
  - **Daily Hardware Strictly Protected**: Verified by automated unit tests to NEVER touch Print Spooler (`Spooler`, `PrintNotify`), Smart Card readers (`SCardSvr`), Bluetooth (`bthserv`), Windows Hello (`WbioSrvc`), Audio (`Audiosrv`), Wi-Fi (`WlanSvc`), Windows Update, or Defender.
- **System-Tray CPU% + RAM% Monitor (Zero Console Window)**:
  - 3 selectable tray display modes: Dual Side-by-Side (CPU% + RAM%), Single Stacked (CPU/RAM), or RAM% only.
  - Manual, scheduled, and threshold auto-clean (with cooldown & optional admin Standby List purge); auto-trims its own working set when minimized to tray.
- **Driverless Live Monitor Tab**:
  - CPU% / GHz, RAM%, GPU% / VRAM (official NVIDIA `nvml.dll` for temp/clock/power; cached Windows counters for AMD/Intel), Network ↓/↑, Disk R/W MB/s, Drive free space, SSD Remaining Lifespan% / Temp / Hours, Laptop Battery Health%. **Zero `WinRing0` driver** (anti-cheat & Defender safe).
- **Maintenance & Network Tools**:
  - One-click Windows Update cache reset, high-speed DNS switcher (Cloudflare / Google / Quad9 / DHCP + flush), silent streaming `DISM /RestoreHealth` and `SFC /scannow`.
- **Full Backup & Per-Item / Batch Revert**:
  - Creates a Windows System Restore Point and snapshots original values to `%LOCALAPPDATA%\WinOptSuite\backup_history.json` before every change.
- **In-App GitHub Auto-Updater**:
  - Quietly checks GitHub Releases on startup (or manually via header button / tray menu), auto-matches your standalone or light `.exe` variant, verifies **SHA-256** against `SHA256SUMS.txt`, and silently self-replaces and relaunches with zero console window.

---

## License

[MIT License](LICENSE) © 2027 **Matt@it診療室**
