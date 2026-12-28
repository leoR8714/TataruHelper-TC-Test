using System;
using System.Numerics;
using AnoMech.Core.Combat.ActionCombat;
using AnoMech.Core.Game;
using AnoMech.Scenarios.ActionLab;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Windows;

public sealed partial class ClientBridgeWindow
{
    private readonly ActionLabInput labInput = new();
    private ActionLabScenario? labFrame;
    private LabState? labState;
    private LabAim labAim;
    private Vector3? labCursor;
    private bool labGuide, labEnded;
    private int? labRole;
    private ActionBoon? labUpgrade;
    private long labFeedbackUntil;
    private string labFeedback = "";
    private bool LabBusy => pending != null || plugin.Controls is not { Busy: false } ||
        Plugin.Multiplayer?.InSession != false || unavailable() != null;

    internal void DispatchLabInput()
    {
        var game = Plugin.Game;
        if (game?.ActiveScenario is not ActionLabScenario run)
        {
            if (labFrame != null)
            {
                labInput.Clear();
                labFrame = null;
                labCursor = null;
                labFeedbackUntil = 0;
            }

            return;
        }
        if (run != labFrame)
        {
            labInput.Clear();
            labFrame = run;
            labCursor = null;
            labFeedbackUntil = 0;
            labRole = null;
            labUpgrade = null;
            labEnded = false;
            labState = null;
            IsOpen = false;
        }
        if (labState != run.State)
        {
            labState = run.State;
            if (run.State is LabState.Choosing or LabState.Reward)
            {
                labInput.Clear();
                labUpgrade = null;
                labRole = null;
                confirm = null;
                IsOpen = true;
            }
        }
        run.Aim = labAim;
        if (!labEnded && run.State is LabState.Won or LabState.Lost or LabState.Failed)
        {
            labEnded = true;
            IsOpen = true;
        }
        if (labRole is { } role)
        {
            labRole = null;
            if (run.State == LabState.Ready && ActionLabInput.Enabled(game, LabBusy)) run.Book.SelectedRole = role;
        }
        run.Cursor = labCursor;
        run.SelectedTarget = Plugin.TargetManager.Target?.GameObjectId ?? 0;
        if (labUpgrade is { } boon)
        {
            labUpgrade = null;
            if (ActionLabInput.Enabled(game, LabBusy)) run.Upgrade(boon);
        }
        var response = labInput.Dispatch(game, plugin.Controls?.Revision ?? -1, LabBusy, Environment.TickCount64);
        if (response == null) return;
        labFeedback = response switch
        {
            ActionResponse.Recovering => "動作尚未恢復",
            ActionResponse.Spent => "技能冷却中",
            ActionResponse.Blocked => run.Note.Length > 0 ? run.Note : "目前無法行動",
            _ => ""
        };
        labFeedbackUntil = Environment.TickCount64 + 450;
    }

    private void OfferLab(ActionButton button)
    {
        if (plugin.Controls is { } controls && Plugin.Game is { ActiveScenario: ActionLabScenario } game)
            labInput.Offer(game, controls.Revision, LabBusy, button, Environment.TickCount64);
    }

    internal void LabCommand(string command)
    {
        switch (command)
        {
            case "light": OfferLab(ActionButton.Light); break;
            case "heavy": OfferLab(ActionButton.Heavy); break;
            case "step": OfferLab(ActionButton.Step); break;
            case "comet": OfferLab(ActionButton.Comet); break;
            case "blade": OfferLab(ActionButton.Blade); break;
        }
    }

    private void DrawLabPanel(Game game, bool busy)
    {
        var run = game.ActiveScenario as ActionLabScenario;
        ImGui.TextColored(Gold, "動作練習場");
        ImGui.SameLine();
        ImGui.TextColored(Quiet, run?.Name ?? (game.ZoneReady ? "選擇模式" : "正在入場"));
        ImGui.Separator();
        ImGui.BeginDisabled(busy || !game.ZoneReady);
        if (confirm != null) ConfirmAction(false, true);
        else
        {
            if (run == null)
            {
                ImGui.TextWrapped("按目前 100 級職業配發 PvP 技能組。首次命中後開戰。");
                if (duty?.id == ActionLabDuty.Id)
                    foreach (var phase in duty.phases)
                        if (Button("lab-" + phase.id, PracticeIcon.Ready, phase.name, Width, phase.validation,
                                !phase.available, phase.id == ActionLabDuty.Drill ? Primary : Base))
                            Send("start", phase: phase.id, seed: phase.id == ActionLabDuty.Rogue ? 0 : ActionLabDuty.Seed, dutyId: ActionLabDuty.Id);
            }
            else
            {
                if (Button("lab-close", PracticeIcon.Ready, "收起設置", Width, "使用遊戲原有熱鍵操作。輸入 /tataruhelper 可再次打開。", color: Primary)) IsOpen = false;
                if (run.Adventure is { } current)
                {
                    DrawAdventureSummary(current);
                    if (run.Ready) DrawLabRole(run);
                }
                else if (run.Ready) DrawLabUpgrades(run);
                if (run.State is LabState.Won or LabState.Lost or LabState.Failed)
                    ImGui.TextColored(run.State == LabState.Won ? Good : Amber, run.State switch
                    { LabState.Won => run.Adventure != null ? "四場全勝，冒險完成" : "對練完成", LabState.Lost => "你倒下了", _ => run.Note });
                ImGui.TextWrapped($"傷害 {run.ActionDamage:N0}  ·  命中 {run.Landed}/{run.Attacks}  ·  治療 {run.Healing:N0}（吸血 {run.Drained:N0}）");
                ImGui.TextWrapped($"閃避 {run.Evades}  ·  反擊 {run.Counters}  ·  中招 {run.Caught}");
                if (run.UsedInvincibility) ImGui.TextColored(Amber, "本輪使用過無敵練習");
                var half = Half;
                if (Button("lab-retry", PracticeIcon.Reset, "重來", half, "重置生命、敵人和連段。"))
                    Send("restart", seed: run.Mode == ActionLabDuty.Rogue ? 0 : ActionLabDuty.Seed, dutyId: ActionLabDuty.Id);
                ImGui.SameLine();
                if (Button("lab-modes", PracticeIcon.Duty, "換模式", half, "結束這一輪並返回模式選擇。")) Send("reset");
            }
            ImGui.Separator();
            ImGui.TextColored(Quiet, "瞄準方式");
            var aim = (int)labAim;
            ImGui.SetNextItemWidth(Width);
            if (ImGui.Combo("##lab-aim", ref aim, "前方輔助\0嚴格面向\0鼠標指向地面\0\0"))
                labAim = (LabAim)aim;
            ImGui.TextWrapped(labAim switch
            {
                LabAim.Assist => "朝前方 36° 內的目標修正方向，優先選中目標。",
                LabAim.Facing => "沿角色面向出手，起手後可邊走邊打。",
                _ => "指向場地確定方向，移到動作欄時保留瞄點。未指向地面時沿面向。"
            });
            ImGui.Checkbox("顯示教學範圍和閃步落點", ref labGuide);
            ImGui.TextWrapped("使用遊戲熱鍵欄。精準閃避後，4 秒內下一次職業攻擊獲得反擊加成。輸入 /tataruhelper 查看本局或退出。");
            if (run is { Ready: true } && Button("lab-god", PracticeIcon.Invincible, game.GodMode ? "關閉本輪無敵" : "開啟本輪無敵",
                    Width, "仍會記錄中招次數。重來或離場時恢復練習前的設置。", color: game.GodMode ? Enabled : Base))
                Send("setInvincible", !game.GodMode);
            if (Button("lab-leave", PracticeIcon.Leave, "返回旅館", Width, "結束練習並返回旅館。")) confirm = "leave";
        }
        ImGui.EndDisabled();
        DrawNotice();
    }

    private void DrawLabUpgrades(ActionLabScenario run)
    {
        var book = run.Book;
        var rules = book.Rules;
        ImGui.Separator();
        ImGui.TextColored(Gold, $"局內強化   {rules.Points} 點    命中 {rules.Progress}/{ActionRules.HitsPerPoint}");
        ImGui.TextWrapped($"吸血 {rules.DrainPercent}%  ·  急速 +{rules.HastePercent}%  ·  每輪重置");
        void Boon(ActionBoon boon, string label, string tip, bool right = false)
        {
            if (right) ImGui.SameLine();
            int rank = rules.Rank(boon), max = ActionRules.Limit(boon);
            ImGui.BeginDisabled(rules.Points == 0 || rank >= max || labUpgrade != null || Plugin.Game.Paused);
            if (ImGui.Button($"{label}  {rank}/{max}###lab-boon-{boon}", new(Half, Em * 1.85f))) labUpgrade = boon;
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(tip);
        }
        Boon(ActionBoon.Comet, rules.Rank(ActionBoon.Comet) == 0 ? "魔彗星" : "隕石", "目標周圍的範圍魔法。第二次強化為自身周圍的隕石。");
        Boon(ActionBoon.Blade, rules.Rank(ActionBoon.Blade) == 0 ? "魔法劍·石化" : "魔法劍·核爆", "近戰單體攻擊。第二次強化後提高後續傷害。", true);
        Boon(ActionBoon.Drain, "吸血 +8%", "按實際扣除的生命值回復，最多 40%。");
        Boon(ActionBoon.Haste, "急速 +15%", "縮短後續技能的讀條和復唱時間。", true);
        Boon(ActionBoon.Surge, "終結爆發", "連擊終結或精準反擊命中後，3 秒內威力提高 50%。");
        DrawLabRole(run);
    }

    private void DrawLabRole(ActionLabScenario run)
    {
        var book = run.Book;
        ImGui.Separator();
        ImGui.TextColored(Quiet, "職能技能（開戰前可換）");
        ImGui.BeginDisabled(run.PartyEngaged);
        int selected = book.SelectedRole;
        ImGui.SetNextItemWidth(Width);
        if (ImGui.Combo("##pvp-role", ref selected, string.Join('\0', Array.ConvertAll(book.RoleActions, book.Name)) + "\0\0")) labRole = selected;
        ImGui.EndDisabled();
        if (book.Loadout.Buttons[0] is 29058 or 29416) ImGui.TextWrapped("需要隊友的衛護或閉式舞姿在單人場不可用。");
        var info = Environment.TickCount64 < labFeedbackUntil && labFeedback.Length > 0 ? labFeedback : run.Note;
        if (info.Length > 0) ImGui.TextColored(Quiet, info);
    }

    internal void DrawActionLab()
    {
        if (Plugin.Game is not { Mode: SessionMode.Local, ActiveScenario: ActionLabScenario run } game ||
            game.Zone != ActionLabZone.Instance || !game.ZoneReady || Plugin.GameGui.GameUiHidden || labFrame != run || !run.Ready) return;
        if (labAim != LabAim.Cursor) labCursor = null;
        else if (!ImGui.GetIO().WantCaptureMouse && !ImGui.GetIO().AppFocusLost)
            labCursor = Plugin.GameGui.ScreenToWorld(ImGui.GetMousePos(), out var world, 100f)
                ? ActionLabInput.Floor(game.World.Coordinates.ToLocal(world)) : null;
        if (labGuide && game.Player is { } player) ActionLabOverlay.Draw(game, run, player);
    }
}
