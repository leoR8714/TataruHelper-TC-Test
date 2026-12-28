using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Multiplayer;
using AnoMech.Network;
using AnoMech.Scenarios;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Utility;

namespace AnoMech.Windows;

// The multiplayer parts of the main window: the setup screen it switches to, the session strip
// under the scenario header, and the session's Start button and scenario settings.
internal sealed class MultiplayerUi
{
    internal static readonly Vector4 GoodColor = new(0.4f, 0.9f, 0.4f, 1f);
    internal static readonly Vector4 WarnColor = new(1f, 0.7f, 0.3f, 1f);
    internal static readonly Vector4 BadColor = new(1f, 0.4f, 0.4f, 1f);
    internal static readonly Vector4 MutedColor = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 CodeColor = new(1f, 0.85f, 0.3f, 1f);
    private string virtualIp = "";
    private string inviteText = "";
    private bool showRoomGuide;
    private const string LockedWhileRunning = "Locked while the fight is running -- changes apply to the next start.";

    private readonly Plugin plugin;
    private readonly MultiplayerManager mp;
    private string joinCode = "";
    private string? embeddedError;
    // Shown until the code is edited.
    private (string Code, string Message)? codeError;

    internal MultiplayerUi(Plugin plugin)
    {
        this.plugin = plugin;
        mp = Plugin.Multiplayer;
    }

    // ---- Setup screen ---------------------------------------------------------------------

    internal void DrawSetupScreen(Action back, bool roomsOnly)
    {
        var scale = ImGuiHelpers.GlobalScale;
        if (ImGui.Button("返回")) back();
        ImGui.SameLine();
        ImGui.TextUnformatted("聯機房間");
        ImGui.Separator();

        if (!Plugin.ClientState.IsLoggedIn || Plugin.Game.Zone != null || !ZoneControl.IsInInn())
        {
            ImGui.TextWrapped("請先回到旅館，再建立或加入房間。");
            return;
        }
        ImGui.InputTextWithHint("##roomHostIp", "房主虛擬 IP（UU 或 Radmin）", ref virtualIp, 32);
        ImGui.TextWrapped("從 UU 的「複製 IP 地址」或 Radmin 視窗複製。同機雙開可填 127.0.0.1。");
        ImGui.BeginDisabled(virtualIp.Trim().Length == 0);
        if (ImGui.Button("建立區域網房間"))
        {
            mp.SetRoomAlias(null);
            embeddedError = mp.CreateRoom(Moniqi.Control.Protocol.RoomOptions.LanPrefix + virtualIp.Trim(), 0);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("建立中繼房間"))
        {
            mp.SetRoomAlias(null);
            embeddedError = mp.CreateRoom(Moniqi.Control.Protocol.RoomOptions.BuiltInRelay, 0);
        }
        ImGui.Separator();
        ImGui.InputTextWithHint("##roomInvite", "邀請碼或小隊密鑰", ref inviteText, 256);
        ImGui.SameLine();
        if (ImGui.Button("加入房間"))
        {
            if (LanInvite.TryParse(inviteText, out var invite))
            {
                mp.SetRoomAlias(null);
                embeddedError = null;
                mp.JoinLan(invite!);
                inviteText = "";
            }
            else if (RoomInvite.TryRelayCode(inviteText, out var relayCode))
            {
                mp.SetRoomAlias(null);
                embeddedError = null;
                mp.JoinRelayRoom(relayCode);
                inviteText = "";
            }
            else if (RoomInvite.TryParse(inviteText, out var direct))
            {
                mp.SetRoomAlias(null);
                embeddedError = null;
                mp.JoinRoom(direct!);
                inviteText = "";
            }
            else embeddedError = "請輸入 6 位邀請碼、完整直連邀請碼，或房主發來的小隊密鑰。";
        }
        if ((embeddedError ?? mp.ConnectionError ?? mp.SessionEndReason) is { } message) ImGui.TextColored(BadColor, message);
        ClientBridgeWindow.DrawRoomGuide(ref showRoomGuide);
        if (roomsOnly || !ImGui.CollapsingHeader("其他中繼伺服器")) return;
        var serverProblem = DrawServer();
        var canConnect = serverProblem == null;
        var relayUrl = Plugin.Config.ActiveRelayUrl();
        var group = RelayGroups.Current;
        ImGui.Spacing();

        const string hostLabel = "Host";
        const string joinLabel = "Join";
        var buttonWidth = MathF.Max(80f * scale,
            MathF.Max(ImGui.CalcTextSize(hostLabel).X, ImGui.CalcTextSize(joinLabel).X) + ImGui.GetStyle().FramePadding.X * 2);
        ImGui.BeginDisabled(!canConnect);
        if (ImGui.Button(hostLabel, new Vector2(buttonWidth, 0)))
        {
            mp.SetRoomAlias(null);
            embeddedError = null;
            codeError = null;
            mp.HostSession(group is null
                ? [relayUrl]
                : RelayGroups.HostOrder(group, Plugin.Config.HostRelayUrl, RelayPings.Of).Select(m => RelayGroups.DialUrl(group, m, relayUrl)).ToList());
        }
        if (serverProblem != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(serverProblem);
        // The code only matters for joining: a hosted session gets one from the server.
        var code = joinCode.Trim().ToUpperInvariant();
        var codeProblem = code.Length == 0 ? "Type the session code first."
            : RelayWire.IsValidCode(code) ? null
            : code.Length != RelayWire.CodeLength ? $"A session code is {RelayWire.CodeLength} characters."
            : "Session codes never contain 0, O, 1 or I. Check it for typos.";
        ImGui.BeginDisabled(codeProblem != null);
        var join = ImGui.Button(joinLabel, new Vector2(buttonWidth, 0));
        ImGui.EndDisabled();
        if ((serverProblem ?? codeProblem) is { } joinBlocked && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(joinBlocked);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100f * scale);
        join |= ImGui.InputTextWithHint("##joincode", "Session code", ref joinCode, 16,
            ImGuiInputTextFlags.CharsUppercase | ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.EndDisabled();
        if (join && canConnect)
        {
            // The server has listed every member of its group, so a code naming none of them is mistyped.
            var problem = codeProblem ?? (group is not null && RelayGroups.Confirmed && group.Member(RelayWire.CodeServer(code)) is null
                ? $"No server has a session {code}. Check the code for typos."
                : null);
            codeError = problem is null ? null : (code, problem);
            if (problem is null)
            {
                mp.SetRoomAlias(null);
                embeddedError = null;
                mp.JoinSession(RelayGroups.JoinUrl(group, code, relayUrl), code);
            }
        }

        if (codeError is { } shown && shown.Code == code)
            ImGui.TextColored(BadColor, shown.Message);
        else if (mp.ConnectionError is { } err)
            ImGui.TextColored(BadColor, $"Connection failed: {err}");
        else if (mp.SessionEndReason is { } endReason)
            ImGui.TextColored(WarnColor, endReason);
    }

    internal const string RelayReadmeUrl = "https://github.com/anomek/AnoMech/blob/master/AnoMech.Relay.Host/README.md";
    private static readonly Vector4 LinkColor = new(0.45f, 0.7f, 1f, 1f);

    internal static void DrawLink(string label, string url)
    {
        ImGui.TextColored(LinkColor, label);
        if (!ImGui.IsItemHovered()) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, ImGui.GetColorU32(LinkColor));
        ImGui.SetTooltip(url);
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) Util.OpenLink(url);
    }

    // The server Host and Join use, as picked in Settings. Returns why it can't be used yet.
    private string? DrawServer()
    {
        var config = Plugin.Config;
        var url = config.ActiveRelayUrl();
        var valid = IsPlausibleRelayUrl(url);
        var (state, needsPassword) = valid ? RelayServerStatus.Of(url) : default;
        var group = valid ? RelayGroups.Current : null;
        if (group is not null) RelayPings.Measure(url, group);

        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled("Server");
        ImGui.SameLine();
        var detailX = ImGui.GetCursorPosX();
        if (valid)
        {
            ImGui.TextUnformatted(config.UseCustomRelay ? url : "Default server");
            ImGui.SameLine();
            DrawServerStatus(state);
        }
        else ImGui.TextColored(WarnColor, "No address set");
        ImGui.SameLine();
        if (ImGui.Button("Change...")) plugin.OpenSettings();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Choose the server in Settings.");
        ImGui.SetCursorPosX(detailX);
        if (group is not null) DrawHostTarget(group);
        else ImGui.TextDisabled(config.UseCustomRelay ? "Custom server" : DefaultRelay.Location);

        if (!valid) return "Enter your server's address in Settings first.";
        if (!needsPassword || config.TokenForRelay(url).Length != 0) return null;
        const string passwordMissing = "This server needs a password. Enter it in Settings.";
        ImGui.TextColored(WarnColor, passwordMissing);
        return passwordMissing;
    }

    // Where a session hosted now would run.
    private void DrawHostTarget(RelayGroupInfo group)
    {
        var chosen = Plugin.Config.HostRelayUrl;
        var target = RelayGroups.HostOrder(group, chosen, RelayPings.Of)[0];
        ImGui.TextDisabled(RelayGroups.SameServer(target.Url, chosen) ? $"{target.Location}{PingSuffix(target.Url)} (picked in Settings)"
            : RelayPings.Of(target.Url) is not null ? $"Closest: {target.Location}{PingSuffix(target.Url)}"
            : RelayPings.Measuring ? "Finding the closest server..."
            : target.Location);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Sessions you host run on this server. Players who join are connected to it automatically.\n" +
                             "Pick a different server in Settings.");
    }

    internal static string PingSuffix(string url) => RelayPings.Of(url) is { } ms ? $" · {ms:F0} ms" : "";

    internal static void DrawServerStatus(RelayServerStatus.Reachability state)
    {
        switch (state)
        {
            case RelayServerStatus.Reachability.Online:
                ImGui.TextColored(GoodColor, "● Online");
                break;
            case RelayServerStatus.Reachability.Unreachable:
                ImGui.TextColored(BadColor, "● Can't reach");
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("No answer from this server. Check the address, or try again later.");
                break;
            default:
                ImGui.TextColored(MutedColor, "● Checking...");
                break;
        }
    }

    // Fails fast on a blank/garbled field, not reachability. A bare "host:port" parses as an
    // absolute URI on its own (scheme "host"), so "://" is checked first.
    internal static bool IsPlausibleRelayUrl(string url)
    {
        var trimmed = url.Trim();
        if (trimmed.Length == 0) return false;
        if (trimmed.Contains("://", StringComparison.Ordinal))
            return Uri.TryCreate(trimmed, UriKind.Absolute, out var explicitUri)
                && explicitUri.Scheme is "ws" or "wss" or "http" or "https";
        return Uri.TryCreate($"ws://{trimmed}", UriKind.Absolute, out var probe) && !string.IsNullOrEmpty(probe.Host);
    }

    // ---- Session strip --------------------------------------------------------------------

    internal void DrawSessionStrip(PartyPanelWindow partyPanel)
    {
        ImGui.AlignTextToFramePadding();
        DrawConnectionDot();
        ImGui.SameLine();

        var joining = !mp.IsHost && !mp.EverHeardFromHost;
        if (mp.IsHostConnecting || joining)
        {
            ImGui.TextUnformatted(mp.IsHostConnecting ? "正在建立房間…" : "正在加入房間…");
            ImGui.SameLine();
            if (StripButton("取消")) LeaveSession();
            return;
        }

        if (mp.IsHost)
        {
            ImGui.TextUnformatted("房主");
            ImGui.SameLine();
            ImGui.TextColored(CodeColor, mp.IsLan ? "區域網房間" : mp.SessionCode);
            ImGui.SameLine();
            if (StripButton(mp.IsLan || mp.Embedded.IsRunning ? "複製小隊密鑰" : "Copy"))
            {
                var invite = mp.FullInvite ?? mp.SessionCode;
                ImGui.SetClipboardText(invite);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(mp.IsLan ? "隊友貼上小隊密鑰即可加入房間。" : mp.Embedded.IsRunning ? "隊友貼上完整邀請碼即可加入房間。" : Plugin.Config.UseCustomRelay
                    ? "Copy the session code. Others join with it and your server's address."
                    : "Copy the session code. Anyone on the default server can join with it.");
        }
        else
        {
            ImGui.TextUnformatted(mp.IsLan ? $"區域網房間 · 房主 {mp.Session.NameOf(mp.Session.HostId)}" : $"房間 {mp.SessionCode} · 房主 {mp.Session.NameOf(mp.Session.HostId)}");
        }

        ImGui.SameLine();
        if (StripButton($"隊伍 {mp.Session.Names.Count}/8###partyToggle")) partyPanel.ToggleRequested();

        if (mp.Embedded.IsRunning)
        {
            ImGui.SameLine();
            ImGui.TextColored(GoodColor, $"Server :{mp.Embedded.Port}");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Running the server on this PC (port {mp.Embedded.Port}). It stops when you leave.");
        }

        ImGui.SameLine();
        MainWindow.PushSemanticColors(MainWindow.StopColor);
        if (StripButton(mp.IsHost ? "解散房間###leave-session" : "離開房間###leave-session")) LeaveSession();
        MainWindow.PopSemanticColors();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(mp.IsHost
                ? "End the session for everyone and go back to solo play."
                : "Leave the session and go back to solo play. Mid-fight this ends the run for everyone.");
    }

    // Where the join is, and how long until it gives up.
    private string JoinProgress()
    {
        var step = mp.IsReconnecting ? "can't reach the server, retrying"
            : mp.IsWaitingForHost ? "waiting for the host to answer"
            : "connecting to the server";
        return $"{step}... ({mp.JoinElapsedSeconds:F0}/{MultiplayerManager.JoinDeadlineSeconds:F0}s)";
    }

    // One fixed height for every strip button, whatever styling each pushes.
    private static bool StripButton(string label) =>
        ImGui.Button(label, new Vector2(0f, ImGui.GetFrameHeight()));

    private void DrawConnectionDot()
    {
        Vector4 color;
        string tooltip;
        if (mp.IsConnected)
        {
            color = mp.IsEncrypted ? GoodColor : WarnColor;
            tooltip = (RelayGroups.LocationOf(mp.RelayUrl) is { } location ? $"Connected to the server in {location}" : "Connected to the server")
                      + (mp.IsEncrypted ? " (encrypted)."
                         : mp.FellBackToUnencrypted ? " -- NOT encrypted, this server doesn't support wss://."
                         : " -- NOT encrypted.");
            if (!mp.SupportsCompression) tooltip += "\nThis server doesn't support compression.";
        }
        else if (mp.IsReconnecting)
        {
            color = WarnColor;
            tooltip = $"Reconnecting to the server... (attempt {mp.ReconnectAttempt})";
        }
        else if (mp.IsHostConnecting || (!mp.IsHost && !mp.EverHeardFromHost))
        {
            color = MutedColor;
            tooltip = "Connecting...";
        }
        else
        {
            color = BadColor;
            tooltip = "Not connected to the server.";
        }
        if (!mp.IsConnected && mp.ConnectionError is { } err) tooltip += $"\nLast error: {err}";

        ImGui.TextColored(color, "●");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);
    }

    internal void LeaveSession()
    {
        mp.LeaveSession();
        // Leave() assumes a zone was entered.
        if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
    }

    // ---- Start ----------------------------------------------------------------------------

    internal void DrawStartButton(Vector2 size, ScenarioSelection? selection)
    {
        if (!mp.IsHost)
        {
            ImGui.BeginDisabled();
            ImGui.Button("Waiting for host###start", size);
            ImGui.EndDisabled();
            return;
        }

        var blocked = StartBlockedReason(mp, selection);
        ImGui.BeginDisabled(blocked != null);
        MainWindow.PushSemanticColors(MainWindow.StartColor);
        if (ImGui.Button($"{(mp.StartWaitingOn != null || mp.IsStartCheckPending ? "Waiting to start..." : "Start")}###start", size))
            mp.StartScenario(selection);
        MainWindow.PopSemanticColors();
        ImGui.EndDisabled();
        if (blocked != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(blocked);
    }

    // Warnings and errors, between the session strip and Start.
    internal void DrawSessionMessages(ScenarioSelection? selection)
    {
        if (mp.IsHostConnecting) return;
        if (!mp.IsHost && !mp.EverHeardFromHost)
        {
            if (mp.ConnectionError is { } joinError) ImGui.TextColored(WarnColor, $"Last attempt: {joinError}");
            return;
        }

        if (!mp.IsConnected)
        {
            ImGui.TextColored(mp.IsReconnecting ? WarnColor : BadColor, mp.IsReconnecting
                ? $"⚠ Reconnecting to the server... (attempt {mp.ReconnectAttempt})"
                : "⚠ Not connected to the server.");
            if (mp.ConnectionError is { } err) ImGui.TextColored(BadColor, $"Last error: {err}");
        }

        // Shown with both checksums rather than as a silently rejected Claim.
        if (!mp.IsHost && mp.IsVersionMismatched(mp.Session.HostId))
        {
            var hostBuild = mp.Session.Builds.GetValueOrDefault(mp.Session.HostId);
            ImGui.TextColored(WarnColor, "⚠ Different AnoMech build than the host -- update before taking a seat.");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Yours: {PluginBuildInfo.Version} ({PluginBuildInfo.ShortChecksum})\nHost: {hostBuild?.Version ?? "?"} ({hostBuild?.ShortChecksum ?? "?"})");
        }

        if (mp.IsHost)
        {
            if (mp.IsStartCheckPending)
                ImGui.TextColored(CodeColor, "Checking everyone's ready...");
            else if (mp.StartWaitingOn is { } waitingOn)
                ImGui.TextColored(CodeColor, $"Waiting for {waitingOn} to settle...");
            else if (mp.StartCheckFailureReason is { } startFail)
                ImGui.TextColored(BadColor, startFail);
            else if (mp.IsConnected && StartBlockedReason(mp, selection) is { } blocked && !mp.Session.Started)
                ImGui.TextColored(WarnColor, $"⚠ {blocked}");
            else if (OwnStartRefusal() is { } own)
                ImGui.TextColored(WarnColor, own);
            else if (mp.RunEndReason is { } runEnd)
                ImGui.TextColored(WarnColor, $"Last run ended: {runEnd}");
        }
        else if (OwnStartRefusal() is { } own)
        {
            ImGui.TextColored(WarnColor, own);
        }
        else if (mp.RunEndReason is { } runEnd)
        {
            ImGui.TextColored(WarnColor, $"Last run ended: {runEnd}");
        }
    }

    // What keeps this client out of a run, shown before anyone presses Start; a settle passes by itself.
    private string? OwnStartRefusal()
        => mp.IsConnected && !mp.Session.Started && ZoneControl.StartBlockedReason(out var settling) is { } blocked && settling == null
            ? $"⚠ You can't start a run yet: {blocked}."
            : null;

    internal static string? StartBlockedReason(MultiplayerManager mp, ScenarioSelection? selection)
    {
        if (!mp.IsConnected) return "Not connected to the server.";
        if (selection is not { Scenario: { } scenario } || !mp.CanHost(scenario))
            return "Select a multiplayer-supported scenario.";
        if (selection.Strat is null) return "No strat available for the selected scenario/region.";
        var conflicts = scenario.SettingsConflicts;
        if (conflicts.Count > 0)
            return $"The fight can't produce these settings together:\n{string.Join("\n", conflicts)}";
        if (mp.Session.ClaimedBy.Values.Any(mp.IsVersionMismatched))
            return "A player is on a different plugin build -- everyone needs to match.";
        if (mp.MyClaimedRole == null) return "請先在控制臺鎖定自己的位置。";
        // A connected person without a seat would be left behind at Start.
        var seated = mp.Session.ClaimedBy.Values.ToHashSet();
        if (mp.Session.Names.Keys.FirstOrDefault(id => !seated.Contains(id)) is var unseated && unseated != Guid.Empty)
            return $"{mp.Session.NameOf(unseated)} 尚未選擇隊伍位置。";
        return null;
    }

    // ---- Scenario settings ----------------------------------------------------------------

    // The host edits the scenario as in solo play; everyone else sees what the host forced.
    // Speed is deliberately absent: a session always runs at 1x.
    internal void DrawScenarioSettings(IScenario scenario)
    {
        if (!mp.IsHost)
        {
            var lines = mp.Session.ScenarioSettings;
            ImGui.TextDisabled(lines.Count == 0 ? "Set by the host -- everything random." : "Set by the host:");
            foreach (var line in lines) ImGui.BulletText(line);
            return;
        }
        if (!mp.CanHost(scenario))
        {
            ImGui.TextDisabled("This scenario doesn't support multiplayer.");
            return;
        }
        ImGui.BeginGroup();
        ImGui.BeginDisabled(mp.Session.Started);
        scenario.DrawSettings();
        ImGui.EndDisabled();
        ImGui.EndGroup();
        if (mp.Session.Started && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(LockedWhileRunning);
        DrawAssignMechanicsButton(scenario, mp.Session.Started, LockedWhileRunning);
        scenario.DrawMultiplayerSettings();
    }

    private const string MechanicsPopupId = "Mechanics###AnoMechAssignMechanics";

    // The mechanic a given player carries (a number, an Accretion, a tether) is a different
    // question from the fight-wide rolls, so it gets its own dialog.
    private static void DrawAssignMechanicsButton(IScenario scenario, bool locked, string lockedReason)
    {
        if (!scenario.HasPerPlayerSettings) return;
        ImGui.BeginDisabled(locked);
        if (ImGui.Button("Assign specific mechanics to players")) ImGui.OpenPopup(MechanicsPopupId);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(locked
                ? lockedReason
                : $"Choose which mechanic each player gets in {scenario.Name}. Anyone left on Auto gets the fight's own roll.");

        if (!ImGui.BeginPopup(MechanicsPopupId)) return;
        ImGui.TextUnformatted($"{scenario.Name}: mechanics per player");
        ImGui.TextDisabled(PerRole.SeatsActive
            ? "Pick a seat, then what that player gets. Anyone left on Auto gets the fight's own roll."
            : "Yours only. Anything left on Auto gets the fight's own roll.");
        ImGui.Separator();
        scenario.DrawPerPlayerSettings();
        ImGui.Separator();
        if (ImGui.Button("Done")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }
}
