using System;
using System.Numerics;
using AnoMech.Control;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.ActionLab;
using AnoMech.Scenarios.Fru.Encounter;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Moniqi.Control.Protocol;

namespace AnoMech.Windows;

public sealed partial class ClientBridgeWindow : Window, IDisposable
{
    private static readonly Vector4 Gold = new(.94f, .81f, .52f, 1);
    private static readonly Vector4 Good = new(.52f, .89f, .72f, 1);
    private static readonly Vector4 Quiet = new(.74f, .78f, .85f, 1);
    private static readonly Vector4 Amber = new(1f, .73f, .45f, 1);
    private static readonly Vector4 Base = new(.19f, .23f, .29f, .95f);
    private static readonly Vector4 Enabled = new(.14f, .36f, .41f, .98f);
    private static readonly Vector4 Primary = new(.14f, .39f, .31f, 1);
    private static readonly Vector4 Danger = new(.47f, .20f, .22f, 1);

    private readonly Plugin plugin;
    private readonly Func<string?> unavailable;
    private readonly PracticeIcons icons = new();
    private Action? pending;
    private string? notice, confirm;
    private long noticeUntil;
    private long dismissedFault, copiedFault;
    private bool showFault;
    private bool errorNotice, compact;
    private DutyInfo? duty;
    private long dutyRevision = -1;
    private PracticeEntry[] entries = [];
    private PracticeEntry? selectedEntry;
    private object? context;
    private float Width => ImGui.GetContentRegionAvail().X;
    private float Half => (Width - ImGui.GetStyle().ItemSpacing.X) / 2;
    private static float Em => ImGui.GetFontSize();

    public ClientBridgeWindow(Func<string?> practiceUnavailable, Plugin plugin)
        : base("塔塔露幫手  ·  副本練習###MoniqiClientBridge")
    {
        this.plugin = plugin;
        unavailable = practiceUnavailable;
        Flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoResize;
        var width = 312 * ImGuiHelpers.GlobalScale;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new(width, 0), MaximumSize = new(width, float.MaxValue) };
    }

    public void Dispose() => pending = null;

    internal static Vector2 VisiblePosition(Vector2 position, Vector2 size, Vector2 origin, Vector2 extent)
    {
        if (extent.X <= 0 || extent.Y <= 0 || size.X <= 0 || size.Y <= 0) return position;
        return Vector2.Clamp(position, origin, origin + Vector2.Max(Vector2.Zero, extent - size));
    }

    private static void KeepPanelVisible()
    {
        // ImGui can restore a saved position with only a sliver of the title bar on screen.
        // Use the panel's own viewport so a detached window can stay on its chosen monitor.
        if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) return;
        var viewport = ImGui.GetWindowViewport();
        if (viewport.IsNull) return;
        var position = ImGui.GetWindowPos();
        var visible = VisiblePosition(position, ImGui.GetWindowSize(), viewport.WorkPos, viewport.WorkSize);
        if (position != visible) ImGui.SetWindowPos(visible, ImGuiCond.Always);
    }

    // Drawing cannot replace a scenario, dispose combat models or start a native cast.
    // Recheck the original session at execution time, including actions queued just before a wipe.
    internal void Tick()
    {
        var action = pending;
        pending = null;
        if (action == null) return;
        try { action(); }
        catch (Exception error)
        {
            var fault = PracticeFault.Prefix(error.Message) ?? PracticeFault.Panel;
            plugin.ReportFault(fault, error);
            Notice(error.Message, true, fault);
        }
    }

    private void Notice(string message, bool failure = false, PracticeFault? fault = null)
    {
        if (failure)
        {
            var tagged = PracticeFault.Prefix(message);
            fault = tagged ?? fault ?? PracticeFault.Panel;
            plugin.ReportFault(fault);
            if (tagged == null) message = fault.WithDetail(message);
        }
        notice = message;
        noticeUntil = Environment.TickCount64 + (failure ? 6500 : 3000);
        errorNotice = failure;
    }

    private void Send(string action, bool enabled = false, string phase = "", int seed = 0, string strategy = "", string dutyId = "")
    {
        if (pending != null || plugin.Controls is not { } controls) return;
        var game = Plugin.Game;
        var room = Plugin.Multiplayer;
        var zone = game.Zone;
        var opening = game.Opening;
        var run = game.LastRun;
        var pull = room.Session.PullId;
        var command = new ControlCommand { action = action, dutyId = string.IsNullOrEmpty(dutyId) ? duty?.id ?? "" : dutyId, phaseId = phase,
            seed = seed, enabled = enabled, strategy = string.IsNullOrEmpty(strategy) ? null : strategy };
        if (action == "start" && command.dutyId == "dragonsong")
            command.rerollOnRetry = opening == null || game.RerollOnRetry;
        if (action == "setLimitBreak") command.limitBreakControl = new() { reserveForPlayer = enabled };
        pending = () =>
        {
            if (game.Zone != zone || game.Opening != opening || game.LastRun != run || room.Session.PullId != pull || controls.Busy)
            {
                Notice("練習狀態已變化，請重新選擇。", true, PracticeFault.Stale);
                return;
            }
            if (action == "medicine")
            {
                if (plugin.TryUseQuickMedicine(out var reason)) Notice("已使用練習爆發藥。");
                else Notice(reason, true);
                return;
            }
            if (action == "leave")
            {
                if (room.InSession && !room.IsHost) controls.Begin(new() { action = "leaveRoom" }, OnResult);
                else plugin.Runs.Leave();
                return;
            }
            if (action == "victory")
            {
                if (game.ActiveScenario is DragonsongRun { ShowingVictory: true } victory) victory.FinishVictory();
                return;
            }
            controls.BeginFromPanel(command, OnResult);
        };
        void OnResult(ControlOutcome result)
        {
            if (!result.Succeeded) Notice(result.Message, true, PracticeFault.ForCommand(action));
            else if (command.dutyId == ActionLabDuty.Id && action is "start" or "restart" && game.ActiveScenario is ActionLabScenario lab)
                IsOpen = lab.HoldCombatClock;
            else if (action == "leaveRoom") ResetLobby();
            else if (action is "returnToOpening" or "setInvincible" or "roomSetup") Notice(result.Message);
            else if (action == "start" && game.Opening != null) Notice("隊伍已就位，可以開始倒計時。");
        }
    }

    private void Send(ControlCommand command)
    {
        if (pending != null || plugin.Controls is not { } controls) return;
        pending = () =>
        {
            try { controls.BeginFromPanel(command, result =>
            {
                if (!result.Succeeded) Notice(result.Message, true, PracticeFault.ForCommand(command.action));
                else if (command.action == "leaveRoom") ResetLobby();
                else if (!string.IsNullOrWhiteSpace(result.Message)) Notice(result.Message);
            }); }
            catch (InvalidOperationException error) { Notice(error.Message, true); }
        };
    }

    public override void Draw()
    {
        KeepPanelVisible();
        if (unavailable() is { } reason) { ImGui.TextWrapped(reason); DrawFault(); return; }
        if (plugin.Controls is not { } controls || Plugin.Game is not { } game)
        {
            ImGui.TextDisabled("練習功能正在初始化…");
            return;
        }

        if (plugin.Cards is { Busy: true } cards)
        {
            ImGui.TextColored(Gold, "鬥地主");
            ImGui.TextWrapped("點選牌桌入座。在桌面遊戲大廳可邀請牌友、發牌和查看計分。");
            if (Button("ddz-view", PracticeIcon.Duty, "回正視角", Width, "將鏡頭對準牌桌。")) cards.Enqueue("view");
            if (Button("ddz-leave", PracticeIcon.Leave, "離開牌室", Width, "結束牌局並返回旅館。")) cards.Enqueue("leave");
            return;
        }
        var mp = Plugin.Multiplayer;
        var inRoom = mp.InSession;
        var owner = !inRoom || mp.IsHost;
        var active = game.ActiveScenario;
        var opening = game.Opening;
        var current = (object?)opening ?? active ?? (object?)game.Zone;
        if (!ReferenceEquals(current, context))
        {
            confirm = null;
            context = current;
            dutyRevision = -1;
        }
        if (controls.Revision != dutyRevision)
        {
            duty = inRoom ? null : controls.SelectedDuty();
            entries = PracticeEntry.Available(duty);
            var selectedPhase = inRoom ? "" : controls.SelectedPhase;
            selectedEntry = PracticeEntry.Selected(entries, selectedPhase);
            dutyRevision = controls.Revision;
        }

        var counting = PullCountdown.Remaining(game);
        var countingDown = counting is > 0 || opening?.Requested == true;
        var waiting = active == null && !countingDown;
        var ready = game.ZoneReady;
        var busy = pending != null || controls.Busy;
        var training = duty?.id == "training";
        var preview = !inRoom && waiting && duty != null
            ? PracticeEntry.Selected(entries, controls.EntryPreview(duty.id)) : null;
        var toConfirm = EntryToConfirm(game, preview);
        var state = game.Zone == null ? "未入場" : !ready ? "載入中" : busy ? "處理中" : countingDown ? "開場倒計時" :
            active != null ? game.Paused ? "已暫停" : game.Status switch
            {
                SessionStatus.Succeeded => "已完成",
                SessionStatus.CompletedWithMistake => "已完成",
                SessionStatus.Failed or SessionStatus.CompletedFailed => "本輪結束",
                _ => "練習中"
            } : opening != null ? inRoom && !owner ? "等待房主" : game.CanPull ? "已就位" : "等待隊伍" :
                inRoom ? "等待隊伍" : toConfirm != null ? "待確認起點" : training ? "請選擇木人配置" : "請選擇起點";
        var statusColor = countingDown ? Gold : active != null || opening != null ? Good : Quiet;
        Header(state, statusColor, inRoom ? owner ? "房主" : "隊員" : "單人", active != null && !countingDown ? game.Events.Elapsed : null);
        if (game.Zone == null)
        {
            DrawLobby(controls, mp, busy);
            DrawNotice();
            return;
        }
        if (!inRoom && game.Zone == ActionLabZone.Instance)
        {
            DrawLabPanel(game, busy);
            return;
        }

        var title = game.Zone == DragonsongZone.Instance ? "龍詩絕境戰" : game.Zone == FruZone.Instance ? "伊甸絕境戰" : duty?.name ?? game.Zone.Name;
        if (!compact || waiting)
        {
            var stage = active switch
            {
                DragonsongRun dragon => PracticeEntry.ForStage("dragonsong", dragon.Current.Phase.Name),
                FruEncounterScenario eden => PracticeEntry.ForStage("fru", eden.CombatPhase.ToString()),
                _ => null
            };
            var entry = inRoom ? ProjectRoomDuty.FromWire(mp.Session.ScenarioIndex)?.Title : selectedEntry?.Label;
            var shown = selectedEntry is { Group: PracticeEntry.MechanicGroup } ? selectedEntry.Label : stage?.Label ?? entry;
            ImGui.Separator();
            ImGui.TextColored(Gold, title);
            if (ImGui.IsItemHovered() && Plugin.ObjectTable.LocalPlayer is { } local)
                ImGui.SetTooltip($"{local.ClassJob.ValueNullable?.Name.ExtractText()}  Lv.{local.Level}");
            if (!inRoom && waiting && duty != null)
                PhasePicker(duty, busy || !ready, preview);
            else if (shown is { Length: > 0 } phase)
            {
                if (ImGui.CalcTextSize(phase).X + ImGui.GetStyle().ItemSpacing.X <=
                    Width - ImGui.CalcTextSize(title).X) ImGui.SameLine();
                ImGui.TextWrapped(phase);
                if (!string.IsNullOrEmpty(entry) && ImGui.IsItemHovered()) ImGui.SetTooltip("練習起點  " + entry);
            }
        }

        ImGui.BeginDisabled(busy);
        if (confirm != null) ConfirmAction(inRoom, owner);
        else if (active is DragonsongRun { ShowingVictory: true } && owner)
        {
            if (Button("victory", PracticeIcon.Victory, "跳過勝利演出", Width, "跳過托爾丹倒下動作。", color: Primary)) Send("victory");
        }
        else if (countingDown)
        {
            var label = counting is > 0 ? $"開戰倒計時  {PullCountdown.DisplaySeconds(counting.Value)} 秒" : "等待開戰";
            if (Button("cancel", PracticeIcon.Countdown, owner ? label + "   ·   取消" : label, Width,
                owner ? "停止倒計時並返回本次選擇的開場。" : "房主掌握倒計時，隊員無需操作。", !owner, Enabled))
                Send("returnToOpening");
        }
        else if (active != null)
        {
            if (Button("retry", PracticeIcon.Reset, training ? "結束木人練習" : "返回開場", Width,
                owner ? "結束本輪，返回所選開場。" : "只有房主可以讓全隊重來。", !owner))
                confirm = training || !game.ManualPulls || game.LastRun?.Interactive != true ? "reset" : "returnToOpening";
        }
        else if (opening != null || inRoom)
        {
            var canPull = owner && (inRoom ? mp.CanBeginCountdown : game.CanPull);
            var seconds = PullCountdown.Clamp(Plugin.Config.PracticeCountdownSeconds);
            if (owner)
            {
                ImGui.SetNextItemWidth(Width);
                if (ImGui.SliderInt("##pullSeconds", ref seconds, PullCountdown.Minimum, PullCountdown.Maximum, "倒計時  %d 秒"))
                    Plugin.Config.PracticeCountdownSeconds = seconds = PullCountdown.Clamp(seconds);
                if (ImGui.IsItemDeactivatedAfterEdit()) Plugin.Config.Save();
            }
            var label = !owner ? "等待房主開始倒計時" : canPull ? $"開始倒計時   ·   {seconds} 秒" :
                mp.WaitingForEntry > 0 ? $"等待 {mp.WaitingForEntry} 名隊員入場" : "等待隊伍就位";
            if (Button("pull", PracticeIcon.Countdown, label, Width,
                canPull ? "倒數結束時開戰。倒數期間可取消。" : "全員進入場地並同步後，由房主發起。", !canPull, Primary, large: true)) Send("pull");
        }
        else if (toConfirm != null)
        {
            if (Button("prepare", PracticeIcon.Ready, "確認起點並就位", Width,
                "按上方起點安排隊伍。就位後可開始倒計時。", color: Primary, large: true))
                SelectEntry(toConfirm);
        }
        if (!inRoom && ready && waiting && opening == null && controls.DragonsongEquipmentNotice is { } notice)
            ImGui.TextWrapped(notice);
        if (ready && confirm == null) DrawTools(game, controls, mp, active != null);
        ImGui.EndDisabled();
        if (active != null && game.World.UnconfirmedHits > 0 && !compact)
            ImGui.TextColored(Amber, $"有 {game.World.UnconfirmedHits} 次效果未確認，練習繼續");
        DrawNotice();
    }

    private void Header(string state, Vector4 color, string role, float? elapsed)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(color, state);
        ImGui.SameLine();
        ImGui.TextColored(Quiet, "·  " + role);
        if (elapsed is { } t)
        {
            ImGui.SameLine();
            ImGui.TextUnformatted($"{(int)t / 60:00}:{(int)t % 60:00}");
        }
        var label = compact ? "展開" : "精簡";
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, Width - ImGui.CalcTextSize(label).X - ImGui.GetStyle().FramePadding.X * 2));
        if (ImGui.SmallButton(label)) compact = !compact;
    }

    internal static PracticeEntry? EntryToConfirm(Game game, PracticeEntry? preview) =>
        game.Mode == SessionMode.Local && game.ZoneReady && game.Opening == null && game.ActiveScenario == null &&
        (game.Zone == DragonsongZone.Instance || game.Zone == FruZone.Instance) ? preview : null;

    private void SelectEntry(PracticeEntry entry) =>
        Send("start", phase: entry.Id, seed: Plugin.Game.Opening?.Parameters.Seed ?? Random.Shared.Next());

    private void PhasePicker(DutyInfo info, bool disabled, PracticeEntry? preview)
    {
        var empty = entries.Length == 0;
        ImGui.BeginDisabled(disabled || empty);
        ImGui.SetNextItemWidth(Width);
        var hint = empty ? "暫無可用起點" : info.id == "training" ? "選擇木人配置…" :
            preview == null ? "選擇練習起點…" : preview.Label;
        if (ImGui.BeginCombo("##entry", selectedEntry?.Label ?? hint))
        {
            string? group = null;
            foreach (var entry in entries)
            {
                if (entry.Group != group && info.id != "training")
                {
                    if (group != null) ImGui.Separator();
                    group = entry.Group;
                    ImGui.TextDisabled(group);
                }
                if (ImGui.Selectable(entry.Label + "###" + entry.Id, entry == selectedEntry) && !disabled && entry != selectedEntry)
                    SelectEntry(entry);
                if (entry == selectedEntry) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        ImGui.EndDisabled();
        if (info.strategies is { Length: > 1 })
        {
            ImGui.SetNextItemWidth(Width);
            var currentStrategy = info.selectedStrategy ?? info.strategies[0];
            ImGui.BeginDisabled(disabled);
            if (ImGui.BeginCombo("##strategy", currentStrategy))
            {
                foreach (var choice in info.strategies)
                    if (ImGui.Selectable(choice, choice == currentStrategy) && choice != currentStrategy)
                        Send("setStrategy", phase: "", strategy: choice);
                ImGui.EndCombo();
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("攻略");
        }
        if (empty && info.id == "fru") ImGui.TextWrapped("請選擇 P1–P5 完整流程，或所列機制練習。");
        else if (ImGui.IsItemHovered() && info.id != "training")
        {
            var mode = info.id == "dragonsong" ? "完整流程從所選階段連續練習至 P7。機制練習從該技能讀條開始，只打這一段。\n" :
                info.id == "fru" ? "完整流程從 P1 可連續練習至 P5。機制練習從該技能讀條開始，只打這一段。\n" : "";
            ImGui.SetTooltip(mode + "切換階段保留本輪種子，繼續上次進度使用存檔種子。團滅後回到所選起點。");
        }
    }

    internal static string CooldownLabel(double remaining)
    {
        if (!double.IsFinite(remaining) || remaining <= 0) return "";
        var seconds = (int)Math.Ceiling(remaining);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    private void DrawTools(Game game, GameRuntimeControlAdapter controls, MultiplayerManager mp, bool active)
    {
        var room = mp.InSession;
        var ai = room ? mp.DebugBotControlled : controls.LocalAi;
        var medicine = controls.MedicineItem;
        var cooldown = CooldownLabel(controls.MedicineCooldown);
        var gap = 4 * ImGuiHelpers.GlobalScale;
        int count = compact ? 1 : room ? 5 : 7;
        var working = Width - count * gap;
        var width = MathF.Floor((working - MathF.Min(working * .42f, 4.65f * Em)) / count);
        var medicineWidth = working - width * count;
        var medicineTip = ai ? "託管時由 AI 管理爆發藥。" : !active || medicine == 0 ? "等待職業戰鬥模型就緒。" :
            game.Paused ? "暫停中" : "使用目前職業的練習爆發藥，不消耗背包物品。";
        if (cooldown.Length > 0) medicineTip = $"爆發藥冷卻  {cooldown}\n" + medicineTip;
        if (Button("potion", PracticeIcon.Medicine, cooldown.Length > 0 ? cooldown : "藥", medicineWidth, medicineTip,
            !active || ai || medicine == 0 || game.Paused || cooldown.Length > 0, item: medicine, timer: cooldown.Length > 0))
            Send("medicine");

        bool Tool(string id, PracticeIcon icon, string fallback, string name, string tip, bool on = false, bool disabled = false)
        {
            ImGui.SameLine(0, gap);
            var state = on ? "  ·  已開啟" : "";
            return Button(id, icon, compact ? name : "", width, name + state + "\n" + tip, disabled,
                on ? Enabled : Base, fallback: fallback);
        }
        var canToggle = room ? mp.CanChangeLiveSeatAi && mp.OwnAiConfirmed : ai || controls.CanEnableLocalAi;
        if (Tool("ai", PracticeIcon.Assist, "AI", "AI 託管", canToggle ? "切換自己座位的 AI 控制。" :
            room ? "請等待開戰和座位同步。" : "請在準備階段開啟。", ai, !canToggle)) Send("setPlayerAi", !ai);
        if (compact) return;

        var brief = game.World.Teaching.BriefEnabled;
        if (Tool("brief", PracticeIcon.Briefing, "簡", "機制簡述", "提示與自己有關的機制。", brief)) Send("setBriefing", !brief);
        if (room)
        {
            if (Tool("god", PracticeIcon.Invincible, "盾", mp.IsHost ? "自己和 AI 無敵" : "個人無敵",
                mp.IsHost ? "房主開啟時，自己和 AI 一起無敵。" : "只保護自己的站位。",
                mp.MySeatProtected, !mp.CanProtectMySeat))
                Send("setInvincible", !mp.MySeatProtected);
            Tool("room", PracticeIcon.Party, "隊", $"{mp.Session.ClaimedBy.Count} 人聯機", "在桌面控制臺調整隊伍。", disabled: true);
            var teach = game.World.Teaching.Enabled;
            if (mp.IsHost && Tool("teach", PracticeIcon.Teaching, "教", "機制教學", "顯示場地標記與教學說明。", teach)) Send("setTeaching", !teach);
            var reserve = game.World.Party.LimitBreak.BotUsageDisabled;
            if (mp.CanAdjustLimitBreak && Tool("lb", PracticeIcon.LimitBreak, "LB", "保留 LB", "禁止 AI 自動使用極限技。", reserve))
                Send("setLimitBreak", !reserve);
        }
        else
        {
            if (Tool("god", PracticeIcon.Invincible, "盾", "無敵練習", "防止死亡，仍然記錄失誤。", game.GodMode))
                Send("setInvincible", !game.GodMode);
            var teach = game.World.Teaching.Enabled;
            if (Tool("teach", PracticeIcon.Teaching, "教", "機制教學", "顯示場地標記與教學說明。", teach)) Send("setTeaching", !teach);
            var reserve = game.World.Party.LimitBreak.BotUsageDisabled;
            if (Tool("lb", PracticeIcon.LimitBreak, "LB", "保留 LB", "禁止 AI 自動使用極限技。", reserve)) Send("setLimitBreak", !reserve);
        }
        var marks = SimParty.AutomaticMarksEnabled;
        if (Tool("marks", PracticeIcon.TargetSign, "標", "自動標記（開啟科技）", "切換副本自動目標標記。聯機時由房主設定。",
            marks, room && !mp.CanSetRoomAiBonuses)) Send("setAutomaticMarks", !marks);
        var reduction = room ? mp.Session.AiBonuses?.tankReductionPercent ?? Plugin.Config.AiTankReductionPercent
            : Plugin.Config.AiTankReductionPercent;
        ImGui.BeginDisabled(room && !mp.CanSetRoomAiBonuses);
        ImGui.SetNextItemWidth(Width);
        if (ImGui.SliderInt("##tankReduction", ref reduction, 0, AiBonusSettings.Maximum, "AI 全局減傷  %d%%"))
            SendReduction(reduction);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("降低隊伍受到的練習傷害。聯機時由房主設定。");
        var returnAfterVictory = Plugin.Config.ReturnAfterVictory;
        if (Tool("returnAfterVictory", PracticeIcon.Leave, "返", "通關後 8 秒返回旅館",
            "關閉時通關後留在場內。開啟後，單人全流程通關約 8 秒自動返回旅館。",
            returnAfterVictory, room))
            SendReturnAfterVictory(!returnAfterVictory);
        var exit = room ? mp.IsHost ? "全隊返回旅館" : "離開房間並返回旅館" : "返回旅館";
        if (Tool("exit", PracticeIcon.Leave, "退", exit, "點選後需要再次確認。")) confirm = "leave";
    }

    private void SendReduction(int percent)
    {
        var current = Plugin.Multiplayer is { InSession: true } room
            ? room.Session.AiBonuses?.Copy() ?? Plugin.Config.ReadAiBonuses()
            : Plugin.Config.ReadAiBonuses();
        current.tankReductionPercent = percent;
        Send(new ControlCommand { action = "setAiBonuses", aiBonuses = current });
    }

    private void SendReturnAfterVictory(bool enabled)
    {
        Send(new ControlCommand
        {
            action = "setPracticeOptions",
            practiceOptions = new PracticeOptionsSnapshot
            {
                suppressBgm = Plugin.Config.SuppressBgm,
                mechanicMarks = Plugin.Config.EnableMechanicResultMarks,
                tankMitigation = Plugin.Config.EnableTankMitigation,
                slidecastWindow = Plugin.Config.CastInterruptThreshold,
                spectatorCamera = Plugin.Config.SpectatorCamera,
                spectatorDistance = Plugin.Config.SpectatorDistance,
                spectatorPitch = Plugin.Config.SpectatorPitch,
                safeMode = Plugin.Config.SafeMode,
                openOnInn = Plugin.Config.OpenSimMenuOnInn,
                eventLogging = Plugin.Config.EnableEventLogging,
                edenFullPractice = Plugin.Config.EnableEdenDevelopmentPractice,
                lastSeed = 0,
                returnAfterVictory = enabled
            }
        });
    }

    private void ConfirmAction(bool inRoom, bool owner)
    {
        var leaving = confirm == "leave";
        var question = leaving ? inRoom && owner ? "結束練習，讓全隊返回旅館？" : "確定離開練習並返回旅館？" :
            inRoom ? "結束本輪，讓全隊回到所選起點？" : "確定結束這一輪練習？";
        ImGui.TextColored(Amber, question);
        var width = Half;
        if (Button("yes", leaving ? PracticeIcon.Leave : PracticeIcon.Reset, leaving ? "確認離開" : "確認結束", width,
            question, color: Danger))
        {
            Send(confirm!);
            confirm = null;
        }
        ImGui.SameLine();
        if (Button("no", PracticeIcon.Ready, "取消", width, "保留目前練習。")) confirm = null;
    }

    private void DrawNotice()
    {
        if (notice != null && Environment.TickCount64 < noticeUntil)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, errorNotice ? Amber : Good);
            ImGui.TextWrapped(notice);
            ImGui.PopStyleColor();
        }
        DrawFault();
    }

    private void DrawFault()
    {
        if (plugin.LastFault is not { } item || item.utcTicks == dismissedFault ||
            PracticeFault.Find(item.code) is not { } fault) return;
        ImGui.Separator();
        if (ImGui.SmallButton($"最近錯誤  {fault.Code}  ·  {(showFault ? "收起" : "查看")}###practice-fault")) showFault = !showFault;
        ImGui.SameLine();
        if (ImGui.SmallButton("忽略###practice-dismiss")) { dismissedFault = item.utcTicks; showFault = false; return; }
        if (!showFault) return;
        ImGui.TextColored(Amber, fault.Title);
        ImGui.TextWrapped(fault.Advice);
        if (ImGui.SmallButton(copiedFault == item.utcTicks ? "已複製報告" : "複製錯誤報告"))
        {
            var assembly = typeof(Plugin).Assembly;
            ImGui.SetClipboardText(fault.Report(item, null, assembly.GetName().Version?.ToString(),
                Cn.CnBuildBinding.VerifiedFramework, assembly.ManifestModule.ModuleVersionId.ToString("D")));
            copiedFault = item.utcTicks;
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("僅複製錯誤碼、時間、版本、構建、系統錯誤號和處理建議。不會上傳日誌。");
    }

    private bool Button(string id, PracticeIcon icon, string label, float width, string tip,
        bool disabled = false, Vector4? color = null, bool large = false, uint item = 0, string fallback = "", bool timer = false)
    {
        var normal = color ?? Base;
        var height = Em * (large ? 2.15f : 1.85f);
        ImGui.PushStyleColor(ImGuiCol.Button, normal);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(normal, Vector4.One, .13f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Vector4.Lerp(normal, Vector4.UnitW, .17f));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4 * ImGuiHelpers.GlobalScale);
        ImGui.BeginDisabled(disabled);
        var pressed = ImGui.Button("###practice-" + id, new(width, height));
        var min = ImGui.GetItemRectMin();
        var draw = ImGui.GetWindowDrawList();
        var text = ImGui.CalcTextSize(label);
        var size = MathF.Min(Em * (large ? 1.6f : 1.38f), width - .3f * Em);
        var space = label.Length == 0 ? 0 : .32f * Em;
        var x = (width - text.X - size - space) / 2;
        var origin = min + new Vector2(x, (height - size) / 2);
        var painted = x >= 0 && icons.Paint(icon, origin, size, item);
        if (!painted && label.Length == 0)
        {
            label = fallback;
            text = ImGui.CalcTextSize(label);
        }
        var tint = ImGui.GetColorU32(ImGuiCol.Text);
        ImGui.EndDisabled();
        if (label.Length > 0)
            draw.AddText(min + new Vector2(painted ? x + size + space : (width - text.X) / 2, (height - text.Y) / 2),
                timer ? ImGui.GetColorU32(Gold) : tint, label);
        if (normal == Enabled)
            draw.AddRectFilled(min + new Vector2(.35f * Em, height - .15f * Em),
                min + new Vector2(width - .35f * Em, height), ImGui.GetColorU32(Good));
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(3);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(tip);
        return pressed && !disabled;
    }

}
