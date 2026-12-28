using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Control;
using AnoMech.Core.Combat;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Training;
using Moniqi.Control.Protocol;

namespace AnoMech.Scenarios.ActionLab;

// Use the same unsynced round floor as training. A separate zone identity keeps
// the control registry, retries and temporary actions local to the lab.
internal sealed class ActionLabZone : IZone
{
    internal static ActionLabZone Instance { get; } = new();
    internal static readonly Phase Arena = new(Instance, "動作練習場", weather: null, bgm: 0);
    public string Name => "動作練習場";
    public uint TerritoryId => TrainingZone.Instance.TerritoryId;
    public Vector3 Origin => TrainingZone.Instance.Origin;
    public bool AppliesDutySync => false;
    public IReadOnlyList<WaymarkLayout> WaymarkPresets => TrainingZone.Instance.WaymarkPresets;
    public DutyInitData DutyInitData => TrainingZone.Instance.DutyInitData;
}

internal sealed class ActionLabDuty(Game game) : IControlDuty
{
    internal const string Id = "actionlab", Drill = "drill", Duel = "duel", Crossfire = "crossfire", Rogue = "rogue";
    internal const int Seed = 1;
    private string lastPhase = Drill;
    public bool OwnsCurrentSession => game.Zone == ActionLabZone.Instance && game.Mode == SessionMode.Local;
    public string CurrentPhaseId => game.ActiveScenario is ActionLabScenario run ? run.Mode : "";
    public DutyInfo Describe() => new()
    {
        id = Id, name = ActionLabZone.Instance.Name, available = true,
        validation = "單人 · 目前 100 級戰鬥職業 · 裝等 735 基準配裝。使用臨時 PvP 技能組。",
        phases = [
            new() { id = Drill, name = "自由練招", available = true, validation = "三個固定木人，嘗試連段、局內強化和新月島技能。" },
            new() { id = Duel, name = "單人對練", available = true, validation = "先出手再開戰。躲開直線和扇形，精準閃避後用職業技反擊。" },
            new() { id = Crossfire, name = "雙敵夾擊", available = true, validation = "近戰追擊與遠程落點交錯。走位引導兩名敵人站成一線。" },
            new() { id = Rogue, name = "肉鴿冒險", available = true, validation = "龍騎士、暗黑騎士、吟遊詩人。七選一開局，携帶技能和遺物挑戰四場戰鬥。" }
        ]
    };

    private static string? Unavailable()
    {
        if (Natives.BattleCharas.LocalPlayer is not { Exists: true, Level: 100 } player ||
            CombatGear100.Find(player.ClassJob, player.Level) == null)
            return "請在旅館切換到已支持的 100 級戰鬥職業。";
        return LabOpponent.Validate(Natives.Data);
    }

    public void Enter(Action<ControlOutcome> completed)
    {
        if (OwnsCurrentSession && game.ZoneReady) { completed(new(true, "動作練習場已就緒。")); return; }
        if (game.Zone != null) { completed(new(false, "請先返回旅館。")); return; }
        if (Unavailable() is { } reason) { completed(new(false, reason)); return; }
        game.ZoneIn(ActionLabZone.Instance, SessionMode.Local, error => completed(new(error == null, error ?? "練習場已就緒。")));
    }

    public void Start(string phaseId, int seed, Action<ControlOutcome> completed)
    {
        if (phaseId is not (Drill or Duel or Crossfire or Rogue)) { completed(new(false, "未知的練習模式。")); return; }
        if (!OwnsCurrentSession || !game.ZoneReady) { completed(new(false, "請等待練習場載入完成。")); return; }
        if (Unavailable() is { } reason) { completed(new(false, reason)); return; }
        if (phaseId == Rogue && Natives.BattleCharas.LocalPlayer.ClassJob is not (22 or 23 or 32))
        { completed(new(false, "肉鴿冒險請在旅館換成 100 級龍騎士、暗黑騎士或吟遊詩人。")); return; }
        var scenario = new ActionLabScenario(phaseId);
        game.StartScenario(new(scenario, new LocalPartyProvider { Solo = true }, null, 0,
            seed > 0 ? seed : phaseId == Rogue ? null : Seed), error =>
        {
            if (error == null) lastPhase = phaseId;
            completed(new(error == null, error ?? "練習開始。"));
        });
    }

    public void Restart(int seed, Action<ControlOutcome> completed) => Start(lastPhase, seed, completed);
    public void Jump(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, completed);
}
