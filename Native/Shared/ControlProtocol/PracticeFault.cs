#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Moniqi.Control.Protocol
{
    // Only catalog entries and typed metadata may cross the copy/share boundary.
    // In particular, exception messages, room details and log lines are for local display only.
    public sealed class PracticeFault
    {
        private static readonly Dictionary<string, PracticeFault> Catalog = new Dictionary<string, PracticeFault>(StringComparer.Ordinal);
        public string Code { get; }
        public string Title { get; }
        public string Advice { get; }
        public string Summary => "[" + Code + "] " + Title;
        public string Message => Summary + "。" + Advice;

        private PracticeFault(string code, string title, string advice)
        {
            Code = "MQ-" + code;
            Title = title;
            Advice = advice;
            Catalog.Add(Code, this);
        }

        public static readonly PracticeFault Load = new("P101", "外掛未能載入", "在對應的藍月或橙月環境檢查更新，重啟練習客戶端。仍失敗時請檢視本機 dalamud.log。");
        public static readonly PracticeFault Compatibility = new("P102", "練習環境未通過相容檢查", "核對遊戲版本與登入入口，在「環境設定」檢查更新。沒有匹配版本時請等待適配。");
        public static readonly PracticeFault Initialize = new("P103", "外掛初始化失敗", "檢查遊戲與衛月版本，更新對應環境後重啟練習客戶端。");
        public static readonly PracticeFault GameBuild = new("P104", "繁中遊戲檔案與練習版本不匹配", "請核對遊戲版本和安裝路徑，更新對應練習元件後重啟遊戲。");
        public static readonly PracticeFault FrameworkBuild = new("P105", "衛月核心檔案未通過版本校驗", "已載入的衛月或 FFXIVClientStructs 版本不受支援。請更新繁中啟動器的衛月並重啟遊戲。");
        public static readonly PracticeFault StructsBuild = new("P106", "FFXIVClientStructs.dll 與衛月不配套", "已載入的 FFXIVClientStructs 版本不受支援。請更新繁中啟動器的衛月並重啟遊戲。");
        public static readonly PracticeFault PluginTarget = new("P107", "外掛與當前衛月渠道不配套", "請從實際使用的藍月或橙月登入入口重新安裝對應外掛並重啟遊戲。");
        public static readonly PracticeFault Run = new("P201", "練習流程更新失敗", "請確認隊伍和當前階段。若進度停滯，返回準備後重新選擇起點。");
        public static readonly PracticeFault Simulation = new("P202", "戰鬥模擬更新失敗", "本輪判定可能不完整。請先記錄階段和發生時機，再返回準備。");
        public static readonly PracticeFault Presentation = new("P203", "場地表現更新失敗", "檢查場地載入和演出。若反覆出現，請結束本輪並重新入場。");
        public static readonly PracticeFault Music = new("P204", "戰鬥音樂同步失敗", "請核對音樂與機制時序，持續異常時重新入場。");
        public static readonly PracticeFault Camera = new("P205", "觀戰鏡頭更新失敗", "請退出觀戰並重新檢查視角。");
        public static readonly PracticeFault Multiplayer = new("P206", "聯機同步更新失敗", "請確認房主和隊員的版本一致，檢查房間連線狀態。");
        public static readonly PracticeFault Countdown = new("P207", "開場倒計時更新失敗", "先核對遊戲內倒計時。若未開戰，請取消倒計時後重新就位。");
        public static readonly PracticeFault Panel = new("P208", "遊戲內面板操作失敗", "請確認場地和隊伍狀態，等當前操作結束後再選擇。");
        public static readonly PracticeFault Control = new("P209", "外掛控制服務異常", "請檢視遊戲內面板，核實練習狀態後再連線控制臺。");
        public static readonly PracticeFault Observation = new("P210", "無法讀取練習狀態", "操作結果可能未確認。請先核對遊戲內狀態，等連線恢復後再操作。");
        public static readonly PracticeFault CommandTimeout = new("P211", "等待練習操作完成超時", "請檢視遊戲內載入、職業和隊伍狀態，確認結果前不要重複提交。");
        public static readonly PracticeFault Native = new("P212", "遊戲狀態同步失敗", "請暫停操作，確認角色及場地恢復正常。持續異常時退出練習並重啟客戶端。");

        public static readonly PracticeFault PipeOpen = new("C101", "無法連線練習外掛", "確認已在對應登入環境啟用塔塔露幫手，選擇正確的遊戲行程後重新連線。");
        public static readonly PracticeFault PipeLost = new("C102", "與練習外掛的連線已中斷", "確認遊戲仍在執行，等待外掛重新載入完成後重新連線。");
        public static readonly PracticeFault PipeTimeout = new("C103", "等待外掛響應超時", "檢查遊戲是否仍在載入、外掛是否已啟用，稍後重新連線。");
        public static readonly PracticeFault PipeOwner = new("C104", "連線與所選遊戲行程不符", "請重新選擇對應的遊戲行程，並確認沒有其他視窗佔用連線。");
        public static readonly PracticeFault Protocol = new("C105", "外掛返回的控制資料無效", "請同時更新控制臺和對應的外掛，重啟練習客戶端後再連線。");
        public static readonly PracticeFault PipeAccess = new("C106", "無法存取本機控制連線", "確認控制臺與遊戲由同一使用者以相同權限啟動。");
        public static readonly PracticeFault Unconfirmed = new("C107", "命令結果尚未確認", "重連後只查詢回執，不會重複執行。請先在遊戲中確認操作結果。");
        public static readonly PracticeFault Stale = new("C108", "練習狀態已變化", "請等待介面重新整理，重新確認場地、職業或隊伍後再操作。");
        public static readonly PracticeFault Rejected = new("C109", "當前狀態不支援該操作", "請確認外掛版本、操作權限與場地狀態，等當前操作結束後再試。");
        public static readonly PracticeFault Command = new("C110", "練習操作未完成", "請檢視當前操作提示，確認遊戲內狀態後再試。");
        public static readonly PracticeFault Busy = new("C111", "外掛控制佇列已滿", "請停止連續提交，等待已傳送的操作完成。");
        public static readonly PracticeFault Entry = new("C112", "未能進入練習場地", "確認角色已進入旅館、未在切換地圖，並檢查職業與裝備要求。");
        public static readonly PracticeFault Opening = new("C113", "練習起點或倒計時未能就緒", "確認職業、陣容和起點。聯機時請等全隊入場並同步，由房主開始倒計時。");
        public static readonly PracticeFault Job = new("C114", "練習職業切換失敗", "請在準備階段核對職業、等級和裝備，等待技能佇列空閒。");

        public static readonly PracticeFault Startup = new("D101", "控制臺無法啟動", "請將完整 Windows 包解壓到可寫目錄，並檢查本機快取目錄的讀寫權限。");
        public static readonly PracticeFault Desktop = new("D102", "控制臺執行異常", "請記錄剛才的操作，重新打開控制臺並核對遊戲內狀態。");
        public static readonly PracticeFault Shortcut = new("D103", "無法建立登入快捷方式", "請選擇可寫的儲存位置，確認舊快捷方式未被佔用。");
        public static readonly PracticeFault Login = new("D104", "練習登入未能啟動", "核對登入入口和繁中遊戲路徑，在對應環境檢查更新後重試。");
        public static readonly PracticeFault LocalLogin = new("D105", "本地練習環境啟動失敗", "核對遊戲路徑和藍月元件，或使用藍月登入、橙月登入。");
        public static readonly PracticeFault Inspect = new("D106", "遊戲連線檢查失敗", "確認遊戲行程仍在執行，檢查程式權限並重新選擇遊戲視窗。");
        public static readonly PracticeFault Overlay = new("D107", "無法重新載入 Cactbot", "請確認 ACT 正在執行，檢查本機 WebSocket 地址及 raidboss 懸浮窗。");
        public static readonly PracticeFault Check = new("U101", "檢查更新失敗", "請核對繁中遊戲路徑和更新源，稍後在訊息中心重新檢查。");
        public static readonly PracticeFault Download = new("U102", "無法取得線上元件", "請檢查網路和更新源。下載線路均不可用時，可使用完整 Windows 包。");
        public static readonly PracticeFault Integrity = new("U103", "元件資料或版本校驗失敗", "請確認遊戲與登入環境匹配，重新獲取完整包。請勿混用藍月和橙月外掛。");
        public static readonly PracticeFault Update = new("U104", "環境更新未完成", "檢查當前登入環境、磁碟空間及檔案佔用，再執行「一鍵檢查更新」。");
        public static readonly PracticeFault Write = new("U105", "檔案存取被拒絕", "請使用可寫目錄，並檢查檔案佔用和本機安全軟體的攔截記錄。");
        public static readonly PracticeFault Missing = new("U106", "找不到所需檔案或目錄", "請核對遊戲路徑，完整解壓 Windows 包並保留同目錄下的所有檔案。");
        public static readonly PracticeFault Unsupported = new("U107", "當前遊戲暫無匹配的練習包", "請確認選中了正確的繁中客戶端，等待對應版本適配。");
        public static readonly PracticeFault DownloadTimeout = new("U108", "等待線上元件超時", "請檢查網路連線和更新源，稍後重試或使用完整 Windows 包。");

        public static readonly PracticeFault Host = new("R101", "建立房間失敗", "請確認上一個房間已關閉，稍後重試。使用直連時請檢查進階選項。");
        public static readonly PracticeFault Listen = new("R102", "無法監聽房間埠", "請更換未被佔用的本機 TCP 埠。使用手動對映時也要修改轉發規則。");
        public static readonly PracticeFault Invite = new("R103", "無法識別房間邀請碼", "請向房主索取最新的 6 位邀請碼或完整直連邀請碼。");
        public static readonly PracticeFault Join4 = new("R104", "連線 IPv4 房主超時", "請確認房間仍開放，檢查 TCP 入站與公網對映。異地也可使用 IPv6 或互通的虛擬區域網。");
        public static readonly PracticeFault Join6 = new("R105", "連線 IPv6 房主超時", "確認雙方 IPv6 可達，房主的路由器與電腦允許 TCP 入站。地址變化後需重新建房。");
        public static readonly PracticeFault HostSilent = new("R106", "已連到房間伺服器，房主未應答", "請房主確認仍線上，然後重新分享當前邀請碼。");
        public static readonly PracticeFault Mapping = new("R107", "未能建立 UPnP 對映", "檢查路由器 UPnP、寬頻公網 IPv4 和埠佔用。也可改用手動對映或 IPv6 直連。");
        public static readonly PracticeFault Renewal = new("R108", "公網對映續租失敗", "舊邀請碼可能已失效。已連線的隊員可繼續練習，本輪結束後請重新建房。");
        public static readonly PracticeFault Cleanup = new("R109", "未能確認臨時對映已移除", "請在路由器中檢查並關閉本房間遺留的 Moniqi 規則。");
        public static readonly PracticeFault Address6 = new("R110", "所選 IPv6 地址不可用", "請重新檢測本機地址。地址變更時，請在本輪結束後重新建房。");
        public static readonly PracticeFault RoomStart = new("R111", "房間開場檢查未通過", "核對外掛版本和站位，確認所有隊員均在旅館且已就緒。");
        public static readonly PracticeFault Disconnect = new("R112", "房間連線中斷", "請檢查房主狀態和網路，等待自動重連。房間已關閉時請使用新邀請碼。");
        public static readonly PracticeFault Refused = new("R113", "房間伺服器拒絕了連線", "請確認房間仍開放、有空位且允許加入，再向房主索取當前邀請碼。");
        public static readonly PracticeFault Relay = new("R114", "暫時連不上房間服務", "請檢查網路並稍後重試，或請房主在進階選項中使用直連。");

        public static PracticeFault? Find(string? code) =>
            code != null && Catalog.TryGetValue(code, out var fault) ? fault : null;

        public static PracticeFault? Prefix(string? text) =>
            text != null && text.Length >= 10 && text[0] == '[' && text[8] == ']' && text[9] == ' '
                ? Find(text.Substring(1, 7)) : null;

        public string WithDetail(string? localDetail) =>
            string.IsNullOrWhiteSpace(localDetail) ? Message : "[" + Code + "] " + localDetail;

        public static PracticeFault ForCommand(string? action) => action switch
        {
            "createRoom" => Host, "joinRoom" or "leaveRoom" => Stale, "roomStart" => RoomStart,
            "enter" => Entry, "start" or "jump" or "restart" or "pull" => Opening,
            "setPracticeJob" or "equipPracticeGearset" => Job, _ => Command
        };

        public DiagnosticSnapshot Stamp(Exception? error = null) => new DiagnosticSnapshot
        {
            code = Code, utcTicks = DateTime.UtcNow.Ticks, hresult = error?.GetBaseException().HResult ?? 0
        };

        public string Report(DiagnosticSnapshot incident, string? consoleVersion, string? pluginVersion,
            string? framework, string? pluginBuildId)
        {
            var report = new StringBuilder("塔塔露幫手 · 錯誤報告").AppendLine().AppendLine(Summary);
            if (incident.utcTicks > 0 && incident.utcTicks <= DateTime.MaxValue.Ticks)
                report.AppendLine("時間  " + new DateTime(incident.utcTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture));
            if (Version.TryParse(consoleVersion, out var desktop)) report.AppendLine("控制臺  " + desktop);
            if (Version.TryParse(pluginVersion, out var plugin)) report.AppendLine("外掛  " + plugin);
            if (framework == "blue" || framework == "soil") report.AppendLine("練習環境  " + (framework == "soil" ? "橙月" : "藍月"));
            if (Guid.TryParseExact(pluginBuildId, "D", out var build)) report.AppendLine("外掛構建  " + build.ToString("D"));
            if (incident.hresult != 0) report.AppendLine("HRESULT  0x" + incident.hresult.ToString("X8", CultureInfo.InvariantCulture));
            return report.Append("處理建議  ").Append(Advice).ToString();
        }
    }
}
