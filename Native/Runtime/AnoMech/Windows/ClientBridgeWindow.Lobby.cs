using System;
using System.Linq;
using AnoMech.Control;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.ActionLab;
using Dalamud.Bindings.ImGui;
using Moniqi.Control.Protocol;
using Starlit.Hall;

namespace AnoMech.Windows;

public sealed partial class ClientBridgeWindow
{
    private enum LobbyPage { Practice, Hall, Rooms }
    private LobbyPage lobbyPage;
    private string lobbyDutyId = "", roomAlias = "", roomInvite = "";
    private bool aliasLoaded;
    private static readonly string[] RoomSeats = ["MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4"];

    internal void OpenRooms()
    {
        lobbyPage = LobbyPage.Rooms;
        IsOpen = true;
        BringToFront();
    }

    internal void ClearOnLogout()
    {
        pending = null;
        notice = confirm = null;
        lobbyDutyId = "";
        ResetLobby();
    }

    private void ResetLobby()
    {
        lobbyPage = LobbyPage.Practice;
        roomInvite = "";
        aliasLoaded = false;
        if (confirm == "leaveRoom") confirm = null;
    }

    private void DrawLobby(GameRuntimeControlAdapter controls, MultiplayerManager mp, bool busy)
    {
        if (mp.InSession)
        {
            lobbyPage = LobbyPage.Rooms;
            roomInvite = "";
            aliasLoaded = false;
            DrawRoom(controls, mp, busy);
            return;
        }

        var atInn = controls.AtPracticeInn;
        ImGui.AlignTextToFramePadding();
        if (lobbyPage == LobbyPage.Practice)
        {
            ImGui.TextColored(Gold, "選擇副本");
            if (Plugin.ObjectTable.LocalPlayer is { } player)
            {
                ImGui.SameLine();
                ImGui.TextColored(Quiet, $"·  {player.ClassJob.ValueNullable?.Name.ExtractText()}  Lv.{player.Level}");
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("使用目前職業入場。配裝與小隊設定可在桌面控制臺調整。");
            }
        }
        else
        {
            ImGui.TextColored(Gold, lobbyPage == LobbyPage.Hall ? "遊戲大廳" : "聯機房間");
            ImGui.SameLine();
            if (ImGui.SmallButton("返回")) ResetLobby();
        }
        ImGui.Separator();
        if (!atInn) ImGui.TextDisabled("請進入旅館房間，等待場地就緒。");
        ImGui.BeginDisabled(busy);
        switch (lobbyPage)
        {
            case LobbyPage.Practice:
                DrawDutyPicker(controls, atInn, busy);
                break;
            case LobbyPage.Hall:
                if (HallFeatures.ActionLabEnabled && Button("lab", PracticeIcon.Duty, "進入動作練習場", Width,
                    "使用目前 100 級戰鬥職業，入場後選擇練招、對練或肉鴿冒險。", !atInn, Primary))
                    Send("enter", dutyId: ActionLabDuty.Id);
                if (plugin.Cards is { } cards && Button("ddz", PracticeIcon.Party, "鬥地主 · 單人開桌", Width,
                    "與兩名電腦牌友對局。聯機開桌請使用桌面遊戲大廳。", !atInn || !controls.CanVisitCardRoom))
                    cards.Enqueue("");
                if (plugin.Cards == null && !HallFeatures.ActionLabEnabled)
                    ImGui.TextWrapped("目前沒有可進入的小遊戲。");
                break;
            case LobbyPage.Rooms:
                DrawRoomSetup(controls, mp);
                break;
        }
        ImGui.EndDisabled();
    }

    private void DrawDutyPicker(GameRuntimeControlAdapter controls, bool atInn, bool busy)
    {
        var choices = controls.PanelDuties;
        var index = Math.Max(0, Array.FindIndex(choices, d => d.Id == lobbyDutyId));
        var empty = choices.Length == 0;
        ImGui.BeginDisabled(empty);
        ImGui.SetNextItemWidth(Width);
        if (ImGui.BeginCombo("##lobby-duty", empty ? "暫無可用副本" : choices[index].Name))
        {
            for (var i = 0; i < choices.Length; i++)
            {
                if (ImGui.Selectable(choices[i].Name, i == index)) lobbyDutyId = choices[i].Id;
                if (i == index) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        ImGui.EndDisabled();
        if (Button("enter", PracticeIcon.Duty, busy ? "正在處理…" : "進入副本", Width,
            "入場後選擇練習起點或木人配置。", empty || !atInn, Primary))
            Send("enter", dutyId: choices[index].Id);
        var half = Half;
        if (Button("hall", PracticeIcon.Victory, "遊戲大廳", half, "查看可用的小遊戲。"))
            lobbyPage = LobbyPage.Hall;
        ImGui.SameLine();
        if (Button("rooms", PracticeIcon.Party, "聯機房間", half, "使用 6 位房間碼加入既有中繼房間。"))
            lobbyPage = LobbyPage.Rooms;
    }

    private void DrawRoomSetup(GameRuntimeControlAdapter controls, MultiplayerManager mp)
    {
        if (!aliasLoaded)
        {
            aliasLoaded = true;
            roomAlias = Plugin.Config.SavedRoomAlias ?? "";
        }
        ImGui.SetNextItemWidth(Width);
        ImGui.InputTextWithHint("##room-alias", "聯機暱稱（留空隨機）", ref roomAlias, 128);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("使用後記住暱稱。清空可重新隨機產生。暱稱對隊友可見。");
        var alias = roomAlias.Trim();
        var validName = alias.Length == 0 || PracticePresentation.IsValidAlias(alias);
        var disabled = !controls.CanManageRooms || !validName;
        var button = Width * .37f;
        var input = Width - button - ImGui.GetStyle().ItemSpacing.X;
        if (Button("room-create", PracticeIcon.Party, "建立房間", Width, "建立後複製 6 位房間碼，私發給隊員。", disabled, Primary))
            Send(new ControlCommand { action = "createRoom", playerAlias = alias, roomOptions = new() });
        ImGui.SetNextItemWidth(input);
        ImGui.InputTextWithHint("##room-invite", "隊員貼上 6 位房間碼", ref roomInvite, 256);
        ImGui.SameLine();
        var validCode = RoomInvite.TryRelayCode(roomInvite, out _);
        if (Button("room-join", PracticeIcon.Ready, "加入房間", button, "貼上房主發來的房間碼後加入。",
            disabled || !validCode, Primary))
            Send(new ControlCommand { action = "joinRoom", playerAlias = alias, roomOptions = new() { invite = roomInvite.Trim() } });
        if (!validName) ImGui.TextWrapped("暱稱限 31 個 UTF-8 位元組，可用漢字、字母、數字、空格和間隔符。");
        else if (!validCode && !string.IsNullOrWhiteSpace(roomInvite)) ImGui.TextWrapped("請貼上房主提供的 6 位房間碼。");
        else ImGui.TextWrapped("房間經由預設中繼連線。建立後把 6 位房間碼發給隊友。");
        if (GameRuntimeControlAdapter.RoomDetail(mp) is { Length: > 0 } detail) ImGui.TextWrapped(detail);
    }

    private static bool RoomConnecting(MultiplayerManager mp) =>
        mp.IsHostConnecting || mp.PreparingRoomMapping || !mp.IsHost && !mp.EverHeardFromHost;

    private void DrawRoom(GameRuntimeControlAdapter controls, MultiplayerManager mp, bool busy)
    {
        var connecting = RoomConnecting(mp);
        var connected = !connecting && mp.IsConnected && !mp.IsReconnecting;
        var state = mp.IsReconnecting ? "正在重連…" : connecting ? mp.IsHost ? "正在建立房間…" : "正在加入房間…" :
            !mp.IsConnected ? "房間已斷線" : mp.IsRunning ? Plugin.Game.ActiveScenario != null ? "聯機練習中" :
            Plugin.Game.Opening?.Ready == true ? "隊伍已就位" : "正在入場…" : mp.LobbyLocked ? "正在檢查全隊…" : "聯機房間";
        ImGui.TextColored(Gold, state);
        if (connected && !mp.LobbyLocked)
        {
            ImGui.SameLine();
            ImGui.TextColored(Quiet, $"·  {(mp.IsHost ? "房主" : "隊員")}  ·  {mp.Session.ClaimedBy.Count}/{mp.Session.Names.Count} 人已就座");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"我的聯機暱稱  ·  {mp.OwnRoomName}\n未佔用的站位由 AI 補齊。");
        }
        ImGui.Separator();
        ImGui.BeginDisabled(busy || !controls.CanManageRooms);
        if (confirm == "leaveRoom") ConfirmAction(true, mp.IsHost);
        else
        {
            if (connected && !mp.LobbyLocked)
            {
                ImGui.BeginDisabled(!controls.RoomLobbyReady(mp));
                DrawRoomSelection(mp);
                ImGui.EndDisabled();
            }
            if (GameRuntimeControlAdapter.RoomDetail(mp) is { Length: > 0 } detail) ImGui.TextWrapped(detail);
            var alias = roomAlias.Trim();
            var validName = alias.Length == 0 || PracticePresentation.IsValidAlias(alias);
            if (alias.Length > 0 && validName && Plugin.Config.SavedRoomAlias != alias)
            {
                Plugin.Config.SavedRoomAlias = alias;
                Plugin.Config.Save();
            }
            var half = Half;
            if (connected && mp.IsHost && mp.FullInvite is { Length: > 0 } invite)
            {
                if (Button("room-copy", PracticeIcon.Party, "複製房間碼", half, "房間碼僅私發給可信隊友。"))
                {
                    ImGui.SetClipboardText(invite);
                    Notice("房間碼已複製。");
                }
                ImGui.SameLine();
            }
            var label = connecting ? "取消連線" : mp.IsHost ? "解散房間" : "離開房間";
            if (Button("room-leave", PracticeIcon.Leave, label, Width, connecting ? "取消本次連線。" : "點選後需要再次確認。"))
            {
                if (connecting) Send("leaveRoom");
                else confirm = "leaveRoom";
            }
        }
        ImGui.EndDisabled();
    }

    private static string RoomTitle(ProjectRoomDuty duty)
    {
        var level = duty.Title.IndexOf(" (Lv.", StringComparison.Ordinal);
        return (level < 0 ? duty.Title : duty.Title[..level]).Replace("絕境戰", "");
    }

    private void DrawRoomSelection(MultiplayerManager mp)
    {
        var selected = ProjectRoomDuty.FromWire(mp.Session.ScenarioIndex);
        if (mp.IsHost)
        {
            static string Group(ProjectRoomDuty duty) => duty.Id.Split('.')[0] switch
            {
                "dragonsong" => "龍詩絕境戰", "fru" => "伊甸絕境戰", "top" => "歐米茄絕境驗證戰",
                "tea" => "絕亞歷山大", "training" => "木人練習場", _ => duty.Title
            };
            var group = selected == null ? null : Group(selected);
            ImGui.SetNextItemWidth(Width);
            if (ImGui.BeginCombo("##room-instance", group ?? "選擇副本…"))
            {
                foreach (var choices in ProjectRoomDuty.ListedDuties.GroupBy(Group))
                {
                    if (ImGui.Selectable(choices.Key, choices.Key == group) && choices.Key != group)
                        Send(new ControlCommand { action = "roomSelect", roomOptions = new() { scenario = choices.First().Id } });
                    if (choices.Key == group) ImGui.SetItemDefaultFocus();
                }
                ImGui.EndCombo();
            }
            ImGui.SetNextItemWidth(Width);
            if (ImGui.BeginCombo("##room-duty", selected == null ? "選擇副本和起點…" : RoomTitle(selected)))
            {
                foreach (var option in ProjectRoomDuty.ListedDuties.Where(d => Group(d) == group))
                {
                    if (ImGui.Selectable(RoomTitle(option) + "###" + option.Id, option == selected) && option != selected)
                        Send(new ControlCommand { action = "roomSelect", roomOptions = new() { scenario = option.Id } });
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip(option.Title);
                    if (option == selected) ImGui.SetItemDefaultFocus();
                }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(selected?.Title ?? "選擇後自動同步給全隊。");
        }
        else ImGui.TextWrapped(selected?.Title ?? "等待房主選擇副本。");

        var seat = mp.MyClaimedRole;
        ImGui.SetNextItemWidth(Width);
        if (ImGui.BeginCombo("##room-seat", seat.HasValue ? "我的站位  ·  " + RoomSeats[(int)seat.Value] : "選擇我的站位…"))
        {
            for (var i = 0; i < RoomSeats.Length; i++)
            {
                var mine = seat == (PartyRole)i;
                var taken = !mine && mp.Session.ClaimedBy.ContainsKey((PartyRole)i);
                ImGui.BeginDisabled(taken);
                if (ImGui.Selectable(RoomSeats[i] + (taken ? "  ·  已佔用" : ""), mine) && !mine && !taken)
                    Send(new ControlCommand { action = "roomSeat", role = i });
                ImGui.EndDisabled();
                if (mine) ImGui.SetItemDefaultFocus();
            }
            if (seat.HasValue && ImGui.Selectable("釋放站位")) Send(new ControlCommand { action = "roomSeat", role = -1 });
            ImGui.EndCombo();
        }
        if (mp.IsHost)
        {
            var waiting = mp.Session.ClaimedBy.Count < mp.Session.Names.Count;
            var arranging = Plugin.Game.ZoneReady && Plugin.Game.Mode == SessionMode.Host;
            if (Button("room-start", PracticeIcon.Ready, waiting ? "等待全員就座" : arranging ? "全隊就位" : "全隊入場", Width,
                arranging ? "套用目前職業、站位和起點，重新準備。空位由 AI 補齊。" : "房間內所有玩家選好站位後，由房主帶隊入場。空位由 AI 補齊。",
                waiting || !seat.HasValue || selected?.Listed != true, Primary))
                Send(new ControlCommand { action = "roomStart", roomOptions = new() { scenario = selected!.Id } });
        }
        else if (seat.HasValue) ImGui.TextDisabled("已就座，等待房主帶隊入場。");
        if (connectedInvincible(mp))
        {
            var god = mp.MySeatProtected;
            if (Button("room-god", PracticeIcon.Invincible, god ? "關閉個人無敵" : "開啟個人無敵", Width,
                    mp.IsHost ? "房主開啟時，自己和 AI 一起無敵。" : "只保護自己的站位，不會改動其他隊員。",
                    !mp.CanProtectMySeat, god ? Enabled : Base))
                Send(new ControlCommand { action = "setInvincible", enabled = !god });
        }
    }

    private static bool connectedInvincible(MultiplayerManager mp) => mp.InSession && mp.IsConnected && !mp.LobbyLocked;
}
