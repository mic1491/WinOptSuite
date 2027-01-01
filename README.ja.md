# WinOptSuite

[![Latest Release](https://img.shields.io/github/v/release/mic1491/WinOptSuite?style=flat-square&color=0ea5e9)](https://github.com/mic1491/WinOptSuite/releases/latest)
[![Build Status](https://img.shields.io/github/actions/workflow/status/mic1491/WinOptSuite/build.yml?style=flat-square)](https://github.com/mic1491/WinOptSuite/actions/workflows/build.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512bd4?style=flat-square)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-10b981?style=flat-square)](LICENSE)

**言語 / Language**：[繁體中文](README.md) | **日本語** | [English](README.en.md)  
**開発者**：**Matt@it診療室**

Windows 10 / 11 向けネイティブ C#（.NET 8 WinForms）ハードウェア認識最適化・ドライバレス監視・トレイ CPU% / RAM% 常駐ツール。  
アプリ内で **繁體中文／日本語／English** をリアルタイム切替できます。

---

## ダウンロード

**[GitHub Releases 最新版](https://github.com/mic1491/WinOptSuite/releases/latest)** から取得してください：
- **`WinOptSuite-win-x64-standalone.exe`**（約 155 MB）：.NET 8 Desktop Runtime 同梱の単一実行ファイル。
- **`WinOptSuite-win-x64-light.exe`**（約 960 KB）：軽量版（.NET 8 Desktop Runtime 導入済み環境向け）。
- **`SHA256SUMS.txt`**：PowerShell の `Get-FileHash <ファイル名> -Algorithm SHA256` で検証可能。

---

## 主な機能

- **ハードウェア自動判定と保護ルール**：
  - **CPU 保護**：Intel 第12〜14世代／Core Ultra ハイブリッドや AMD マルチコアの Core Parking・コア無効化は一切行いません。
  - **SSD / HDD 自動切替**：SSD では検索インデックス・SysMain・TRIM を維持し、HDD のみ手動化して常時 I/O 負荷を軽減。
  - **ノートPC / デスクトップ分離**：ノートPCは電池切れ損失を防ぐため休止状態を保持（AC 高性能／電池バランス）；デスクトップは `hiberfil.sys` 解放、USB 省電力無効、画面オフ／スリープ個別設定に対応。
- **厳選 Chris Titus WinUtil 安全最適化（全項目復元可）**：
  - Windows 11 従来の完全な右クリックメニュー復元（適用・復元時にエクスプローラー自動再起動）、タスクバー右クリック「タスクの終了」、ウィジェット／ニュース無効、Windows Update 帯域制限解除、GPU ドライバ自動上書き防止、NTFS 最終アクセス書込無効。
  - **日常機器を厳格に保護**：プリンター（`Spooler`）、ICカードリーダー（`SCardSvr`）、Bluetooth、Windows Hello、音声、Wi-Fi、Windows Update、Defender には一切触れません（自動テストで保証）。
- **トレイ CPU% ＋ RAM% 常駐（黒窓なし）**：
  - 3種類の表示形式（2アイコン並列／1アイコン上下2段／RAM% のみ）、手動・定期・しきい値自動メモリ整理、最小化時の自己メモリ解放。
- **ドライバレス「リアルタイム監視」タブ**：
  - CPU%・クロック、RAM%、GPU%・VRAM（NVIDIA 公式 `nvml.dll` で温度・消費電力対応）、ネットワーク速度、ディスク I/O、ドライブ空き容量、SSD 残り寿命%・温度・稼働時間、ノートPCバッテリー健康度。**`WinRing0` 不使用**のためウイルス対策誤検知やアンチチート競合ゼロ。
- **保守・ネットワークツール**：
  - Windows Update キャッシュリセット、ワンクリック高速 DNS 切替（Cloudflare / Google / Quad9 / DHCP）、黒窓なしの `DISM`・`SFC /scannow` 実行。
- **アプリ内 GitHub 自動アップデート**：
  - 起動時のサイレント確認およびヘッダーボタン／トレイメニューからの手動確認に対応。実行中の単独版／軽量版 `.exe` に一致するアセットを自動選択し、`SHA256SUMS.txt` で検証した上で黒窓なしに自動置換・再起動します。

---

## ライセンス

[MIT License](LICENSE) © 2027 **Matt@it診療室**
