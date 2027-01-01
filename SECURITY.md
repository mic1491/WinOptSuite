# Security Policy / 安全性聲明

**Developer / 開發者**: Matt@it診療室

## Design Principles / 安全設計原則

1. **Zero Risky Kernel Drivers（不載入風險核心驅動）**
   - WinOptSuite does **not** bundle or load `WinRing0` or any unsigned kernel driver.
   - Live monitoring uses only native Windows APIs (`GetSystemTimes`, `GlobalMemoryStatusEx`, `MSFT_StorageReliabilityCounter`, Windows Performance Counters) and NVIDIA's official driver library (`nvml.dll`) if already installed on the system.
   - Safe for Windows Defender and anti-cheat systems (e.g., Vanguard, EAC, BattlEye).

2. **Zero Telemetry & Offline-First（零雲端遙測）**
   - WinOptSuite never sends telemetry, personal data, or hardware data to any external server.
   - The built-in GitHub updater only performs read-only HTTPS GET requests to `api.github.com/repos/mic1491/WinOptSuite/releases/latest` (and downloads verified release assets exclusively from `github.com` / `*.githubusercontent.com` after checking `SHA256SUMS.txt`). All core features work 100% offline.

3. **Full Reversibility & Guardrails（完整備份與硬體保護）**
   - Every reversible Registry, Service, and Power change is snapshotted to `%LOCALAPPDATA%\WinOptSuite\backup_history.json` before execution and can be reverted individually or by batch.
   - System Restore Point creation is enabled by default before applying changes.
   - Automated unit tests enforce that critical services (Print Spooler, Smart Card readers, Bluetooth, Windows Hello, Audio, Wi-Fi, Windows Update, Defender) are never modified.

4. **Binary Verification（檔案完整性驗證）**
   - All official releases are built transparently via GitHub Actions on `windows-latest` and include `SHA256SUMS.txt`.
   - Verify downloaded `.exe` files in PowerShell:
     ```powershell
     Get-FileHash .\WinOptSuite-win-x64-standalone.exe -Algorithm SHA256
     ```

## Reporting a Vulnerability / 回報安全問題

If you discover a security issue or unsafe system modification behavior, please open an issue on [GitHub Issues](https://github.com/mic1491/WinOptSuite/issues) with reproduction steps and your Windows version.
