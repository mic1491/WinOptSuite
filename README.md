# WinOptSuite

Windows 10 / 11 原生 C# (.NET 8 WinForms) 硬體感知系統優化與系統匣記憶體監控工具。  
支援介面即時切換：**繁體中文（預設）／日本語／English**。

---

## 主要功能

1. **硬體與系統自動偵測**
   - Windows 10 / 11（以 `CurrentBuildNumber >= 22000` 辨識 Windows 11）
   - CPU 型號、實體核心／執行緒數（自動區分老雙核、Intel 12/13/14 代與 Core Ultra 大小核、AMD 多核）
   - RAM 容量與即時使用率（`<= 8GB` 與 `>= 16GB` 自動分流）
   - 系統磁碟類型 SSD / HDD 與 NTFS TRIM 狀態（`MSFT_PhysicalDisk` + `MSFT_Partition`）
   - 裝置類型（筆電含電池／桌機無電池）、AC/電池狀態、休眠狀態
   - 顯示卡（GPU）型號與驅動版本

2. **三大模式與硬體自動保護規則**
   - **8GB 筆電版**：關閉背景 App、移除啟動延遲、減少動畫與透明效果、`MenuShowDelay = 0`、關閉 Game DVR / Telemetry / Copilot / 消費者廣告 / Bing 建議、非必要服務改手動；**強制預設保留休眠**避免沒電遺失工作；插電高效能、電池平衡。
   - **桌機效能版**：高效能電源計畫、關閉休眠（`powercfg /h off` 釋放 `hiberfil.sys`）、關閉 USB 選擇性暫停、獨立設定 AC 關閉螢幕與進入睡眠時間。
   - **安全版**：僅預設勾選 100% 可還原且安全風險項目（排除清除暫存與關閉休眠）；套用前自動建立還原點。
   - **CPU 排程保護**：現代 Intel 大小核與 AMD 多核絕不修改 Core Parking 或停用核心，交由 Windows 排程器穩定處理。
   - **SSD / HDD 分流**：SSD 自動保留搜尋索引（`WSearch`）與 `SysMain`，並檢查 TRIM；HDD 自動將兩者改為手動減少讀寫卡頓。
   - **Chris Titus WinUtil 安全精選（依 Win10/11 與桌機/筆電自動篩選）**：關閉活動歷程同步、意見反應提醒、Wi-Fi 感知熱點回報、Windows Update 僅限區網傳遞、啟用儲存空間感知器、檔案總管預設開啟「本機」並隱藏 OneDrive 廣告、Win11 關閉小工具與開啟工作列右鍵「結束工作」、Win10 關閉新聞與興趣、桌機預設關閉滑鼠加速（筆電保留觸控板加速）、延伸安全背景服務改手動。
   - **日常硬體零影響保護**：嚴格不碰印表機（`Spooler` / `PrintNotify`）、讀卡機（`SCardSvr` 健保卡／自然人憑證）、藍牙（`bthserv`）、Windows Hello（`WbioSrvc`）、音效（`Audiosrv`）、Wi-Fi（`WlanSvc`）、Windows Update 與 Defender。

3. **開機啟動項管理**
   - 讀取 `HKCU/HKLM Run`、`WOW6432Node Run` 與啟動資料夾。
   - 採用 Windows 原生 `StartupApproved` 機制，與工作管理員完全同步、可隨時啟用或停用。

4. **預裝軟體（AppX）清理**
   - 僅列出經篩選的非核心預裝 App（明確排除 Microsoft Store、Defender、終端機、計算機、記事本、相片與執行庫）。
   - 全背景隱藏執行 PowerShell，不跳黑窗；移除後可從 Microsoft Store 重新安裝。

5. **系統匣常駐與 CPU% / RAM% 監控（零黑窗）**
   - 採用 Windows 原生 `GetSystemTimes` + `GlobalMemoryStatusEx` 即時監控 CPU% 與 RAM%（幾乎零耗資源），每次更新皆釋放舊 HICON 防漏水。
   - 支援三種系統匣顯示模式自由切換：**雙圖示並排（CPU% 藍底 + RAM% 綠底）**、**單圖示上下雙排（上 CPU% / 下 RAM%）**、**僅顯示 RAM%**（高負載自動變橘／紅）。
   - 支援**手動清理**、**排程清理**、**超過門檻自動清理（含冷卻時間）**與可選的 Standby List 清理（需系統管理員）。
   - `RAM >= 16GB` 預設關閉自動清理並顯示建議橫幅。
   - 支援透過排程工作建立「開機自動隱藏常駐（`--tray`）」，避免跳黑窗與重複 UAC。

6. **完整備份與復原**
   - 每次真實修改前，將 Registry 原始值（含原本不存在的鍵／整層子機碼如 Win11 傳統右鍵選單）、服務啟動類型、電源設定寫入 `%LOCALAPPDATA%\WinOptSuite\backup_history.json`。
   - 支援**單項復原**、**整批復原**與快速開啟 Windows 系統還原（`rstrui.exe`）。

7. **即時監控分頁（純淨免驅動）**
   - 監看 CPU% / 頻率、RAM%、GPU% / VRAM（NVIDIA 透過官方 `nvml.dll` 顯示溫度與功耗）、即時網速（↓/↑）、磁碟讀寫（MB/s）、各磁碟槽剩餘空間、SSD 剩餘壽命% / 溫度 / 通電時數與筆電電池健康度。
   - **絕不載入 `WinRing0`**，零防毒誤報、不衝突遊戲防作弊。

8. **維護與網路工具分頁**
   - 一鍵清空重置 Windows Update 下載快取（修復更新卡在 0% / 99%）。
   - 一鍵切換高速 DNS（Cloudflare `1.1.1.1` / Google `8.8.8.8` / Quad9 `9.9.9.9` / 恢復 DHCP）＋ 清除 DNS 快取。
   - 一鍵背景執行 `DISM /RestoreHealth` 與 `sfc /scannow`（即時輸出進度，不跳黑窗）。

---

## 命令列參數

- `--tray`：啟動時直接隱藏至右下角系統匣，不顯示主視窗。
- `--dry-run`：啟動時預設勾選乾跑預覽模式，僅列出計畫操作而不修改系統。

---

## 預編譯執行檔（`dist/`）

- `dist/win-x64-standalone/WinOptSuite.exe`：單檔獨立免安裝版（內含 .NET 8 Desktop Runtime，直接執行即可）。
- `dist/win-x64-light/WinOptSuite.exe`：輕量版（需電腦已安裝 .NET 8 Desktop Runtime）。

> **建議首次實測流程**：先以 `--dry-run` 或勾選「乾跑預覽模式」檢視將修改的項目，確認無誤後再以「系統管理員」身分套用。

---

## 在 Windows 上自行重新建置

```powershell
.\build-windows.ps1
```

---

## 日本語 / English Quick Notes

- **日本語**: 「言語」ドロップダウンから `日本語` にいつでも切り替え可能です。まずはドライラン（プレビュー）モードで変更内容を確認し、必要に応じて管理者として再起動して適用してください。
- **English**: Switch languages live from the top-right dropdown (`繁體中文` / `日本語` / `English`). Run with `--dry-run` first to review planned changes before applying as Administrator. Every reversible change is snapshotted to `%LOCALAPPDATA%\WinOptSuite\backup_history.json`.
