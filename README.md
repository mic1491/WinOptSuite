# WinOptSuite

[![Latest Release](https://img.shields.io/github/v/release/mic1491/WinOptSuite?style=flat-square&color=0ea5e9)](https://github.com/mic1491/WinOptSuite/releases/latest)
[![Build Status](https://img.shields.io/github/actions/workflow/status/mic1491/WinOptSuite/build.yml?style=flat-square)](https://github.com/mic1491/WinOptSuite/actions/workflows/build.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512bd4?style=flat-square)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20x64-0078d6?style=flat-square)](#)
[![License: MIT](https://img.shields.io/badge/License-MIT-10b981?style=flat-square)](LICENSE)

**語言 / Language**：**繁體中文** | [日本語](README.ja.md) | [English](README.en.md)  
**開發者**：**Matt@it診療室**

Windows 10 / 11 原生 C#（.NET 8 WinForms）硬體感知系統優化、純淨免驅動即時監控與系統匣 CPU% / RAM% 常駐工具。  
介面支援即時切換：**繁體中文（預設）／日本語／English**。

---

## 快速下載（Latest Release）

前往 **[GitHub Releases 最新版本](https://github.com/mic1491/WinOptSuite/releases/latest)** 下載：

| 版本 | 檔案名稱 | 適用對象 |
| :--- | :--- | :--- |
| **獨立免安裝版** | `WinOptSuite-win-x64-standalone.exe`（約 155 MB） | 內含 .NET 8 Desktop Runtime，下載直接執行 |
| **輕量版** | `WinOptSuite-win-x64-light.exe`（約 960 KB） | 電腦已安裝 .NET 8 Desktop Runtime，檔案最小 |
| **校驗檔** | `SHA256SUMS.txt` | 以 `Get-FileHash <檔名> -Algorithm SHA256` 驗證完整性 |

> **首次使用建議**：先勾選「**乾跑預覽模式**」（或使用 `WinOptSuite.exe --dry-run`）檢視預計修改項目，確認無誤後再點右上角「以系統管理員重啟」套用。

---

## 核心特色

1. **硬體與系統自動偵測分流**
   - 偵測 Windows 10 / 11（`Build >= 22000`）、CPU 型號與核心數、RAM 容量、系統磁碟 SSD/HDD 與 TRIM、筆電（含電池）／桌機、GPU。
   - **CPU 排程保護**：辨識 Intel 12/13/14 代與 Core Ultra 大小核、AMD 多核，**絕不修改 Core Parking 或停用核心**，交由 Windows 原生排程器穩定運作；僅對老雙核／8GB 以下積極減背景。
   - **SSD / HDD 分流**：SSD 保留搜尋索引（`WSearch`）與 `SysMain` 並檢查 TRIM；HDD 才自動將兩者改手動減少讀寫卡頓。
   - **RAM 分流**：`<= 8GB` 預設積極減背景與開啟門檻清理；`>= 16GB` 僅做安全優化，預設不亂清記憶體。

2. **三大模式 ＋ Chris Titus WinUtil 安全精選**
   - **8GB 筆電版**：關閉背景 App／啟動延遲／動畫／透明效果／Game DVR／Telemetry／Copilot／消費者廣告／Bing 建議、服務改手動；**強制預設保留休眠**避免沒電遺失工作，插電高效能、電池平衡。
   - **桌機效能版**：高效能電源計畫（另可選用「終極效能」）、關閉休眠釋放 `hiberfil.sys`、關閉 USB 選擇性暫停、關閉背景電源節流與滑鼠加速、獨立設定螢幕與睡眠時間。
   - **安全版**：僅預設勾選 100% 可還原的安全項目（排除清暫存與關休眠），套用前先建立系統還原點。
   - **Win10 / Win11 專屬 WinUtil 安全優化**：Win11 恢復傳統完整右鍵選單（含完整刪機碼復原＋自動重載 Explorer）、Win11 工作列右鍵「結束工作」與關閉小工具、Win10 關閉新聞與興趣、解除 Windows Update 下載頻寬限速（維持僅限區網不對外 P2P 上傳）、禁止自動覆蓋顯卡驅動、停用 NTFS 最後存取時間寫入、檔案總管預設開啟「本機」並隱藏廣告。

3. **日常硬體零影響保護（自動化測試把關）**
   - 嚴格不碰 **印表機**（`Spooler`、`PrintNotify`）、**讀卡機**（`SCardSvr` 健保卡／自然人憑證）、**藍牙**（`bthserv`）、**Windows Hello**（`WbioSrvc`）、**音效**（`Audiosrv`）、**Wi-Fi**（`WlanSvc`）、**Windows Update** 與 **Defender**。

4. **系統匣常駐（CPU% ＋ RAM%，零黑窗）**
   - 原生 `GetSystemTimes` + `GlobalMemoryStatusEx` 即時監控，支援三種顯示模式：**雙圖示並排（CPU% 藍底 + RAM% 綠底）**、**單圖示上下雙排**、**僅顯示 RAM%**。
   - 支援手動清理、排程清理、超過門檻自動清理（含冷卻時間）與可選 Standby List 清理。
   - 縮小至系統匣時自動釋放閒置工作集，開機 `--tray` 隱藏常駐不跳黑窗、不漏 GDI Handle。

5. **純淨免驅動「即時監控」分頁**
   - 監看 CPU% / 頻率、RAM%、GPU% / VRAM（NVIDIA 透過官方 `nvml.dll` 顯示溫度與功耗；AMD/Intel 走 Windows 原生快取計數器）、即時網速、磁碟讀寫、各槽剩餘空間、SSD 剩餘壽命% / 溫度 / 通電時數、筆電電池健康度。
   - **絕不載入 `WinRing0`**，零防毒誤報、不衝突遊戲防作弊。

6. **開機啟動項、預裝軟體（AppX）與維護工具**
   - 與工作管理員同步的 `StartupApproved` 開機管理。
   - 嚴格保護核心系統 App 的 AppX 勾選清理（移除後可從 Microsoft Store 裝回）。
   - 一鍵重置 Windows Update 下載快取、一鍵切換高速 DNS（Cloudflare / Google / Quad9 / DHCP）＋ 清除快取、一鍵背景執行 `DISM` 與 `SFC /scannow`。

7. **程式內一鍵檢查與自動更新（GitHub Releases）**
   - 啟動時靜默檢查是否有新版本（離線不跳錯），有更新時右上角按鈕自動亮綠提示「`有新版 vX.Y.Z！`」，也可從右下角系統匣右鍵隨時點選「`檢查 GitHub 更新`」。
   - 自動配對對應的獨立版或輕量版 `.exe`，下載完成自動比對 `SHA256SUMS.txt` 校驗碼，驗證無誤後無黑窗自動替換並重啟。

8. **完整備份與單項／整批復原**
   - 每次修改前自動快照至 `%LOCALAPPDATA%\WinOptSuite\backup_history.json`，隨時可單項復原、整批復原或開啟 Windows 系統還原（`rstrui.exe`）。

9. **IT 診療室全能工具箱（v1.5.0）**
   - **一鍵電腦健檢報告（HTML）**（硬體、各槽空間、SSD 壽命/溫度、電池健康度、BSOD 藍屏傾印、近 7 天系統重大錯誤）、**設定檔範本匯出/匯入（JSON）**、**Ping 延遲測試** 與 **Wi-Fi 密碼檢視**。
   - **常用裝機軟體（`winget`）** 14 款靜默勾選安裝與一鍵全部更新。
   - **驅動程式一鍵備份／還原**（`DISM /export-driver` + `pnputil /add-driver`）與**舊版驅動殘留安全清理**（嚴格保護現行與印表機／讀卡機）。
   - **桌面／文件／圖片一鍵備份與安全轉移至 D 槽**（`robocopy` 先複製確認再切換，保留原檔不刪）。
   - **C 槽前 20 大目錄分析**、**WinSxS 深度瘦身**、**Chrome / Edge 快取安全清理**、**原生深色模式**、**硬體健康主動預警**、**全螢幕遊戲專注模式**，以及 `--apply <mode> --silent` 無人值守 CLI 模式。

---

## 命令列參數

- `--tray`：啟動時直接隱藏常駐右下角系統匣。
- `--dry-run`：啟動時預設勾選乾跑預覽模式（不實際修改系統）。

---

## 自行建置（Windows）

```powershell
.\build-windows.ps1
```

---

## 版本紀錄與安全性

- 完整版本變更請見 [CHANGELOG.md](CHANGELOG.md)
- 安全原則與驗證方式請見 [SECURITY.md](SECURITY.md)
- 授權條款：[MIT License](LICENSE) © 2027 **Matt@it診療室**
