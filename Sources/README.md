# `Sources/` 目錄說明

本目錄包含繁中版的工程交接紀錄，以及從上游 [florence130/Moniqi.Practice](https://github.com/florence130/Moniqi.Practice) 保留的戰鬥數值、副本機制與參考資料。

- **繁中版使用與安裝說明**：請見 [`.github/README.md`](../.github/README.md) 或前往 [Releases](https://github.com/leoR8714/TataruHelper-TC-Test/releases) 下載繁中桌面控制台。
- **繁中版各版本改動摘要**：請見倉庫根目錄 [修改記錄.md](../修改記錄.md)。

## 主要檔案與子目錄

| 路徑 | 說明 |
| --- | --- |
| [DEVELOPMENT-HANDOFF.md](DEVELOPMENT-HANDOFF.md) | 繁中版各版本的建置雜湊（SHA-256）、測試結果、發布 commit 與歷史交接紀錄（最新紀錄置頂） |
| `Combat/` | 21 職業戰鬥規則 JSON（`Rules/`）、公式研究與固定版本的上游 `xivintheshell` 原始碼 |
| `Encounters/` | 絕龍詩（`DSR/`）、絕伊甸（`Fru/`）、絕神兵（`Uwu/`）等副本的隊伍數值、時間軸與機制參考資料 |
| `Media/` | 副本／場景媒體資料對照快照（如 `InstanceContent.json`） |
| `CURRENT-STATE.md` / `PRODUCT-REQUIREMENTS.md` / `DEVELOPMENT.md` 等 | 保留自上游的架構與歷史規格文件 |

> **備註**：`Combat/`、`Encounters/` 與部分架構文件多數保留上游原有的英文／簡中技術內容與固定 commit 快照，以利日後追蹤與對齊上游更新；繁中版實際變更與驗證紀錄請以 [修改記錄.md](../修改記錄.md) 及 [DEVELOPMENT-HANDOFF.md](DEVELOPMENT-HANDOFF.md) 頂部條目為準。
