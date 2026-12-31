# 塔塔露幫手｜繁中版 — 原始碼與開發說明

本分支（`source`）維護 **塔塔露幫手｜繁中版** 的完整原始碼，移植並改編自上游 [florence130/Moniqi.Practice](https://github.com/florence130/Moniqi.Practice) 與 [anomek/AnoMech](https://github.com/anomek/AnoMech)。

## 版本與分發結構

| 項目 | 位置 | 說明 |
| --- | --- | --- |
| **Dalamud 插件庫**（目前 `1.0.6.15`） | [`main` 分支](https://github.com/leoR8714/TataruHelper-TC-Test/tree/main) | 僅放 `pluginmaster.json`、`packages/tataruhelper/*.zip`、`LICENSE` 與安裝說明 |
| **繁中桌面控制台**（目前 `1.0.6.2`） | [Releases](https://github.com/leoR8714/TataruHelper-TC-Test/releases) | 提供 `TataruHelper-TC-Console-1.0.6.2.zip`（含 `MoniqiConsole.exe` 與 `首次使用.txt`） |
| **完整原始碼** | [`source` 分支](https://github.com/leoR8714/TataruHelper-TC-Test/tree/source)（本分支） | 插件原始碼、測試、建置腳本、資料規格與變更紀錄 |

## 支援副本與打法

- **絕龍詩（`dragonsong`，Lv.90 / i605 同步）**：支援連續 `P1 -> P7`、各階段開場與單一機制練習；內建 **莫古力/子言** 與 **TUUF** 兩套 AI 策略。
- **絕伊甸（`fru`，Lv.100 / i735 同步）**：支援連續 `P1 -> P5`、各階段開場與單一機制練習；內建 **國服野隊** 與 **日野** 兩套 AI 策略。
- **木人練習場（`training`）**：提供 Lv.90 / Lv.100 多種站位佈局。
- **單人與多人聯機房間**：支援由 AI 隊友補位，以及區域網路／中繼多人房間練習。
- 介面與教學提示皆已在地化為繁體中文（`tataruhelper.dll` + 桌面控制台 `MoniqiConsole.exe`）。

## 倉庫目錄結構

```text
├── .github/README.md     # GitHub source 分支首頁顯示的使用說明
├── README.md             # 繁中版原始碼與開發說明（本檔）
├── 修改記錄.md           # 繁中版各版本改動、測試與發布紀錄
├── Native/               # C# 插件本體、戰鬥引擎適配與共用 IPC 協定
│   ├── Runtime/          # AnoMech 繁中版主方案（tataruhelper.dll 與 AnoMech.Tests）
│   ├── JobEngine/        # 職業循環 JS 執行器（Jint）
│   ├── BossModAdapter/   # 固定版本 BossMod 適配層
│   └── Shared/           # Named Pipe v2 通訊協定
├── Sources/              # 工程交接紀錄與上游戰鬥／副本資料規格（見 Sources/README.md）
└── Tools/                # 桌面控制台、橋接測試、快取與隔離打包腳本
    ├── AnoMechReuse/     # SinglePath.targets 與 Build-SinglePathCandidate.ps1
    ├── PracticeConsole/  # WPF 桌面控制台（MoniqiConsole.exe）
    ├── ControlBridgeTests/
    └── Use-ProjectCache.ps1
```

## 繁中版開發、測試與打包要點

- **環境與快取**：執行 `dotnet` 前請先設定 `MONIQI_CACHE_ROOT` 並載入 `Tools\Use-ProjectCache.ps1`，將暫存、NuGet 與建置產物導向獨立快取目錄。
- **測試基準（Dalamud 13）**：執行 `Native/Runtime/tests/AnoMech.Tests/AnoMech.Tests.csproj` 必須指向 **Dalamud API 13** 參考組件（`-p:DalamudLibPath=...`），切勿使用 API 14 的 `Hooks\dev`。
  - 若測試專案包含仍引用 API 15 成員的檔案，請透過 `-p:CustomAfterMicrosoftCommonTargets=<excludes.targets>` 於 `CoreCompile` 前排除不相容測試檔。
- **隔離建置候選包**：
  - 插件版本號維護於 `Tools/AnoMechReuse/integration/SinglePath.targets`。
  - 使用 `Tools/AnoMechReuse/integration/Build-SinglePathCandidate.ps1` 建置至隔離快取目錄，**不要覆蓋正在執行的遊戲或已安裝插件目錄**。
- **API Level 慣例**：
  - 打包出的 zip 內 `tataruhelper.json` 維持 `DalamudApiLevel: 15`。
  - `main` 分支公開的 `pluginmaster.json` 必須維持 JSON 陣列（`[...]`）並標記 `DalamudApiLevel: 13`。
- **提交與推送**：
  - 繁中版原始碼推至本倉庫的 `source` 分支，插件包與 `pluginmaster.json` 推至 `main` 分支；切勿推送到上游 `florence130/Moniqi.Practice`。

## 文件索引

| 文件 | 說明 |
| --- | --- |
| [修改記錄.md](修改記錄.md) | 繁中版各版本（`1.0.6.x`）功能調整、測試與發布紀錄 |
| [Sources/README.md](Sources/README.md) | `Sources/` 資料目錄結構與上游參考檔說明 |
| [Sources/DEVELOPMENT-HANDOFF.md](Sources/DEVELOPMENT-HANDOFF.md) | 建置 SHA-256、測試回執與歷史交接總帳 |
| [Native/Runtime/LICENSE.md](Native/Runtime/LICENSE.md) | AGPL-3.0-or-later 授權全文 |
| [Tools/PracticeConsole/THIRD-PARTY-NOTICES.txt](Tools/PracticeConsole/THIRD-PARTY-NOTICES.txt) | 第三方組件授權聲明 |

## 開源授權

- 插件核心（`tataruhelper.dll` / `Native/Runtime`）依 **GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later)** 授權（見 [Native/Runtime/LICENSE.md](Native/Runtime/LICENSE.md)）。
- 第三方依賴授權：XIVInTheShell、NAudio.Core、NAudio.WinMM、NVorbis、Jint、Acornima 為 MIT 類授權；BossModAdapter 為 BSD-3-Clause。
