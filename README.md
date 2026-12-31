# 塔塔露幫手｜繁中版

原版為 <a href="https://github.com/florence130/Moniqi.Practice">Moniqi.Practice</a>，這是繁中移植版，目前尚在測試階段。

繁中版 FF14 練習外掛，用來在旅館單人/多人練習絕龍詩與絕伊甸。 

這只是 Dalamud plugin，必須搭配 [Releases](https://github.com/leoR8714/TataruHelper-TC-Test/releases) 內的繁中適配塔塔露幫手 Console 使用。 

## 使用網址安裝

1. 開啟 Dalamud 設定，找到「自訂插件庫／Custom Plugin Repositories」。
2. 新增以下網址，啟用並儲存設定：

```text
https://raw.githubusercontent.com/leoR8714/TataruHelper-TC-Test/main/pluginmaster.json
```

3. 開啟插件安裝器，搜尋 **塔塔露幫手**。
4. 安裝「塔塔露幫手」。

## 開始練習

1. 進入旅館房間。
2. 用桌面控制台或 `/tataruhelper` 選擇副本與開場。
3. 絕龍詩可以使用莫古力/子言或 TUUF。
4. 絕伊甸可以使用國服野隊或日野。
5. 結束後返回旅館。

這是非官方第三方工具。

副本機制、技能手感和傷害數值可能與正式副本有差異。遊戲更新後，請先確認此外掛版本與遊戲版本相符。

## 授權條款與原始碼

- 插件核心（`tataruhelper.dll`）基於 AnoMech 與 Moniqi.Practice，依 **GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later)** 授權（完整授權條款見 [LICENSE](LICENSE)）。
- 繁中版完整修改後原始碼位於本倉庫的 [`source` 分支](https://github.com/leoR8714/TataruHelper-TC-Test/tree/source)（各版本變更紀錄詳見 `source` 分支之 `修改記錄.md`）。
- 上游來源：
  - [anomek/AnoMech](https://github.com/anomek/AnoMech)（AGPL-3.0-or-later）
  - [florence130/Moniqi.Practice](https://github.com/florence130/Moniqi.Practice)
- 第三方依賴授權：XIVInTheShell、NAudio.Core、NAudio.WinMM、NVorbis 為 MIT；BossModAdapter 為 BSD-3-Clause。
