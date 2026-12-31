# 塔塔露幫手｜繁中版（原始碼分支）

**[下載繁中控制台 · Releases（1.0.6.2）](https://github.com/leoR8714/TataruHelper-TC-Test/releases)**　·　[插件庫分支（`main`）](https://github.com/leoR8714/TataruHelper-TC-Test/tree/main)　·　[修改記錄](../修改記錄.md)　·　[工程驗證紀錄](../Sources/DEVELOPMENT-HANDOFF.md)

本分支存放 **塔塔露幫手｜繁中版** 的完整原始碼。編譯後的插件包與 Dalamud 自訂插件庫位於 [`main` 分支](https://github.com/leoR8714/TataruHelper-TC-Test/tree/main)，桌面控制台則提供於 [Releases](https://github.com/leoR8714/TataruHelper-TC-Test/releases)。

> 目前插件版本：`1.0.6.15`　·　繁中桌面控制台版本：`1.0.6.2`

## 安裝與使用方式

1. **安裝插件**
   - 開啟繁中 Dalamud 設定，找到「自訂插件庫／Custom Plugin Repositories」。
   - 新增以下網址、啟用並儲存設定：
     ```text
     https://raw.githubusercontent.com/leoR8714/TataruHelper-TC-Test/main/pluginmaster.json
     ```
   - 開啟插件安裝器，搜尋並安裝 **塔塔露幫手**。
2. **下載並執行桌面控制台**
   - 前往 [Releases](https://github.com/leoR8714/TataruHelper-TC-Test/releases) 下載 `TataruHelper-TC-Console-1.0.6.2.zip` 並解壓至獨立資料夾（內附 `首次使用.txt`）。
   - 執行 `MoniqiConsole.exe`（繁中適配版控制台必須搭配上述插件使用）。
3. **開始練習**
   - 進入遊戲內的旅館房間。
   - 透過桌面控制台或遊戲內指令 `/tataruhelper` 選擇副本、起始階段或單一機制練習，支援單人與多人聯機房間。
   - **絕龍詩（Lv.90）**：支援 **莫古力/子言** 與 **TUUF**。
   - **絕伊甸（Lv.100）**：支援 **國服野隊** 與 **日野**。
   - **木人練習場**：支援 Lv.90 / Lv.100 練習。
   - 結束後返回旅館即可還原角色狀態。

## 注意事項

- 本工具為非官方第三方練習工具，僅供私人測試與機制熟悉使用，請自行評估遊戲規則與帳號風險。
- 副本機制、技能手感、時間軸與傷害數值可能與正式副本存在差異。
- 遊戲版本更新後，請先確認插件與客戶端版本是否相符再行載入。

## 開源授權與致謝

- 副本模擬核心基於 Anomek 的 [AnoMech](https://github.com/anomek/AnoMech) 修改（原始提交 `5d5dce2309efafae0338099e17f0fd5007eddf04`），[修改後原始碼](../Native/Runtime) 依 [AGPL-3.0-or-later](../Native/Runtime/LICENSE.md) 授權發布。
- 上游移植來源：[florence130/Moniqi.Practice](https://github.com/florence130/Moniqi.Practice)。
- [第三方組件聲明](../Tools/PracticeConsole/THIRD-PARTY-NOTICES.txt)　·　[開發與建置說明](../README.md)　·　[Sources 資料目錄說明](../Sources/README.md)
