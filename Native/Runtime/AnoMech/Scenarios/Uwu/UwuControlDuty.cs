using System;
using System.Linq;
using AnoMech.Control;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using Moniqi.Control.Protocol;

namespace AnoMech.Scenarios.Uwu;

internal sealed class UwuControlDuty(Game game) : IControlDuty
{
    private static IScenario[] Practices() => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone == UwuZone.Instance).ToArray();
    private string lastPhase = nameof(UwuGarudaOpening);
    public bool OwnsCurrentSession => game.Zone == UwuZone.Instance;
    public string CurrentPhaseId => OwnsCurrentSession && game.ActiveScenario is { } active ? active.GetType().Name : "";
    public DutyInfo Describe() => new()
    {
        id = "uwu", name = "究極神兵絕境戰", available = true, validation = "70 級 · 裝等同步 375 · 專項練習",
        phases = Practices().Select(s => new PhaseInfo { id = s.GetType().Name, strategy = s.AiStrats.FirstOrDefault()?.Name, name = s switch
        {
            UwuGarudaOpening => "迦樓羅開場",
            UwuGarudaThermal => "迦樓羅覺醒 · 低氣壓與連線",
            UltimatePredation.UltimatePredationScenario => "究極追擊",
            UltimateSuppression.UltimateSuppressionScenario => "究極壓制",
            _ => s.DisplayName()
        }, available = true, validation = s switch
        {
            UwuGarudaOpening => "副坦接刺羽 · 集火柔羽 · 摩擦消層 · 姐妹連線覺醒",
            UwuGarudaThermal => "從刺羽致死開始 · 場中消層 · 雙線接取",
            _ => "獨立機制練習"
        } }).ToArray()
    };

    public void Enter(Action<ControlOutcome> completed)
    {
        if (OwnsCurrentSession && game.ZoneReady && game.Mode == SessionMode.Local) { completed(new(true, "已進入究極神兵絕境戰")); return; }
        game.ZoneIn(UwuZone.Instance, SessionMode.Local, error => completed(new(error == null, error ?? "已進入究極神兵絕境戰")));
    }

    public void Start(string phaseId, int seed, Action<ControlOutcome> completed)
    {
        var practice = Practices().FirstOrDefault(s => s.GetType().Name == phaseId);
        if (practice == null || !OwnsCurrentSession) { completed(new(false, practice == null ? "未找到所選練習" : "請先進入究極神兵絕境戰")); return; }
        int role = NpcControlService.For(game).PlayerRoleOverride;
        var roster = new UwuPracticeParty(role >= 0 ? (PartyRole)role : null);
        if (practice is UwuGarudaOpening) practice = new UwuGarudaOpening { PartyAttacks = true };
        game.StartScenario(new RunScenarioParams(practice, roster, 0, 0, seed), error =>
        {
            if (error == null) lastPhase = phaseId;
            completed(new(error == null, error ?? "已啟動練習"));
        });
    }
    public void Restart(int seed, Action<ControlOutcome> completed) => Start(lastPhase, seed, completed);
    public void Jump(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, completed);
}
