using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Control;
using AnoMech.Core.Game;
using AnoMech.Scenarios.Dragonsong.P2SanctityMeteors;
using AnoMech.Scenarios.Dragonsong.P2SanctityOfTheWard;
using AnoMech.Scenarios.Dragonsong.P2StrengthOfTheWard;
using AnoMech.Scenarios.Dragonsong.P5DeathOfTheHeavens;
using AnoMech.Scenarios.Dragonsong.P5WrathOfTheHeavens;
using AnoMech.Scenarios.Dragonsong.P6Dragons;
using AnoMech.Scenarios.Dragonsong.P7DragonKing;
using Moniqi.Control.Protocol;

namespace AnoMech.Scenarios.Dragonsong;

// The bridge also exposes individual mechanic blocks for development. Both player pickers
// select the same phase openings and the listed mechanic practices from this catalog.
public sealed class DragonsongControlDuty : IControlDuty
{
    private const string Validation = "莫古力打法：從任一階段開始都會連續打到P7，Boss只在被擊殺或到達血量門檻時結束（玩家AI預設開啟，可在開始前關閉）。";
    private const string MechanicValidation = "從所選機制的技能讀條開始，僅練習這一段。";
    internal const string ResumeId = nameof(DragonsongRun) + ".ResumePractice";
    internal const string StrengthPracticeId = "DragonsongP2StrengthPractice";
    internal const string SanctityPracticeId = "DragonsongP2SanctityPractice";
    internal const string WrathPracticeId = "DragonsongP5WrathPractice";
    internal const string DeathPracticeId = "DragonsongP5DeathPractice";
    internal const string P6FirstHalfPracticeId = "DragonsongP6FirstHalfPractice";
    internal const string P6SecondHalfPracticeId = "DragonsongP6SecondHalfPractice";
    internal const string AkhMornPracticeId = "DragonsongP7AkhMornPractice";
    private readonly Game game;
    private readonly DragonsongPracticeSave progress;

    public DragonsongControlDuty(Game game) : this(game, Plugin.PluginInterface?.GetPluginConfigDirectory()) { }

    internal DragonsongControlDuty(Game game, string? directory)
    {
        this.game = game;
        progress = new(directory);
    }

    private string lastPhaseId = "";

    private static IReadOnlyList<IScenario> Scenarios
        => [.. ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone == DragonsongZone.Instance), new DragonsongP5Run(), new DragonsongThordanCheckpoint(), new DragonsongRun()];

    private static string Id(IScenario scenario) => scenario.GetType().Name;

    private static bool IsMechanic(string phaseId) => phaseId is StrengthPracticeId or SanctityPracticeId
        or WrathPracticeId or DeathPracticeId or P6FirstHalfPracticeId or P6SecondHalfPracticeId or AkhMornPracticeId;

    private static string MechanicLabel(string phaseId) => phaseId switch
    {
        StrengthPracticeId => "P2 雷槍I&II",
        SanctityPracticeId => "P2 聖杖I&II",
        WrathPracticeId => "P5 風槍",
        DeathPracticeId => "P5 死刻",
        P6FirstHalfPracticeId => "P6 前半",
        P6SecondHalfPracticeId => "P6 後半",
        AkhMornPracticeId => "P7 百京核爆劍",
        _ => phaseId
    };

    private static DragonsongP6WyrmsbreathScenario P6FirstHalf() => new()
    {
        MechanicCastStart = true,
        MechanicCastAt = DragonsongP6State.Tethers1At
    };

    private static DragonsongP6WrothFlamesScenario P6SecondHalfWroth() => new()
    {
        MechanicCastStart = true,
        MechanicCastAt = DragonsongP6State.WrothCastAt
    };

    private static IScenario Preview(string phaseId) => phaseId switch
    {
        StrengthPracticeId => new DragonsongP2StrengthOfTheWardScenario { MechanicCastStart = true },
        SanctityPracticeId => new DragonsongP2SanctityOfTheWardScenario(),
        WrathPracticeId => new DragonsongP5WrathOfTheHeavensScenario { MechanicCastStart = true },
        DeathPracticeId => new DragonsongP5DeathOfTheHeavensScenario { MechanicCastStart = true },
        P6FirstHalfPracticeId => P6FirstHalf(),
        P6SecondHalfPracticeId => P6SecondHalfWroth(),
        AkhMornPracticeId => new DragonsongP7Scenario { MechanicCastStart = true },
        _ => Scenarios.First(s => Id(s) == phaseId)
    };

    private static IScenario CreateMechanic(string phaseId) => phaseId switch
    {
        StrengthPracticeId => new DragonsongMechanicPractice("P2 雷槍I&II",
            [new DragonsongP2StrengthOfTheWardScenario { MechanicCastStart = true }]),
        SanctityPracticeId => new DragonsongMechanicPractice("P2 聖杖I&II",
            [new DragonsongP2SanctityOfTheWardScenario(), new DragonsongP2SanctityMeteorsScenario()]),
        WrathPracticeId => new DragonsongMechanicPractice("P5 風槍",
            [new DragonsongP5WrathOfTheHeavensScenario { MechanicCastStart = true }]),
        DeathPracticeId => new DragonsongMechanicPractice("P5 死刻",
            [new DragonsongP5DeathOfTheHeavensScenario { MechanicCastStart = true }]),
        P6FirstHalfPracticeId => new DragonsongMechanicPractice("P6 前半", [P6FirstHalf()]),
        P6SecondHalfPracticeId => new DragonsongMechanicPractice("P6 後半",
            [P6SecondHalfWroth(), new DragonsongP6TouchdownScenario()]),
        AkhMornPracticeId => new DragonsongMechanicPractice("P7 百京核爆劍",
            [new DragonsongP7Scenario { MechanicCastStart = true }]),
        _ => throw new InvalidOperationException("Unknown Dragonsong mechanic practice")
    };

    public bool OwnsCurrentSession => game.Zone == DragonsongZone.Instance;
    // A phase started on its own runs as DragonsongRunFrom; it still reads as the phase that was chosen.
    public string CurrentPhaseId => (game.ActiveScenario ?? game.Opening?.Parameters.Scenario) is { } active && active.Phase.Zone == DragonsongZone.Instance
        ? active is DragonsongRunFrom or DragonsongMechanicPractice ? lastPhaseId : Id(active) : "";

    public DutyInfo Describe()
    {
        var scenarios = Scenarios;
        var info = new DutyInfo
        {
            id = "dragonsong", name = "龍詩絕境戰（重構）", available = true, validation = Validation,
            phases = scenarios.Select(s => new PhaseInfo
            {
                id = Id(s), strategy = s.AiStrats.FirstOrDefault()?.Name,
                name = s.DisplayName(),
                available = true, validation = Validation
            }).Concat(
            [
                new PhaseInfo { id = StrengthPracticeId, strategy = new DragonsongP2StrengthOfTheWardScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P2 雷槍I&II", available = true, validation = MechanicValidation },
                new PhaseInfo { id = SanctityPracticeId, strategy = new DragonsongP2SanctityOfTheWardScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P2 聖杖I&II", available = true, validation = MechanicValidation },
                new PhaseInfo { id = WrathPracticeId, strategy = new DragonsongP5WrathOfTheHeavensScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P5 風槍", available = true, validation = MechanicValidation },
                new PhaseInfo { id = DeathPracticeId, strategy = new DragonsongP5DeathOfTheHeavensScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P5 死刻", available = true, validation = MechanicValidation },
                new PhaseInfo { id = P6FirstHalfPracticeId, strategy = new DragonsongP6WyrmsbreathScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P6 前半", available = true, validation = MechanicValidation },
                new PhaseInfo { id = P6SecondHalfPracticeId, strategy = new DragonsongP6WrothFlamesScenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P6 後半", available = true, validation = MechanicValidation },
                new PhaseInfo { id = AkhMornPracticeId, strategy = new DragonsongP7Scenario().AiStrats.FirstOrDefault()?.Name,
                    name = "P7 百京核爆劍", available = true, validation = MechanicValidation }
            ]).Concat(ResumeEntry(scenarios)).ToArray()
        };
        PracticeStrategyRuntime.Publish(info);
        return info;
    }

    private static string SavedOpening(DragonsongBookmark saved, IReadOnlyList<IScenario> scenarios) =>
        saved.Phase == DragonsongZone.Thordan.Name ? nameof(DragonsongThordanCheckpoint) :
        Id(scenarios.First(s => s.Phase.Name == saved.Phase));

    private IEnumerable<PhaseInfo> ResumeEntry(IReadOnlyList<IScenario> scenarios)
    {
        if (progress.Saved is { } saved)
            yield return new PhaseInfo { id = ResumeId, resumePhaseId = SavedOpening(saved, scenarios),
                strategy = scenarios[0].AiStrats.FirstOrDefault()?.Name, name = $"繼續龍詩練習 · {saved.Phase}", available = true,
                validation = $"從 {saved.Phase} 開場重新練習，使用存檔種子 {saved.Seed} 和當前配隊的初始資源。" };
    }

    public void Enter(Action<ControlOutcome> completed) => Enter(nameof(DragonsongRun), completed);

    public void Enter(string phaseId, Action<ControlOutcome> completed)
    {
        if (OwnsCurrentSession && game.ZoneReady && game.Mode == SessionMode.Local) { completed(new(true, "Already in Dragonsong")); return; }
        var scenarios = Scenarios;
        if (phaseId == ResumeId && progress.Saved is { } saved) phaseId = SavedOpening(saved, scenarios);
        var preview = IsMechanic(phaseId) ? Preview(phaseId) : scenarios.FirstOrDefault(s => Id(s) == phaseId);
        game.EnterPractice(preview?.PreparationPhase ?? DragonsongZone.Knights,
            error => completed(new(error == null, error ?? "Entered Dragonsong")));
    }

    public void Start(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, null, completed);

    internal void Start(string phaseId, int seed, DragonsongTarget[]? targets, Action<ControlOutcome> completed, bool rerollOnRetry = false)
    {
        var scenarios = Scenarios;
        if (phaseId == ResumeId)
        {
            if (progress.Saved is not { } saved) { completed(new(false, "沒有可恢復的龍詩階段存檔。")); return; }
            phaseId = SavedOpening(saved, scenarios);
            seed = saved.Seed;
        }
        if (!IsMechanic(phaseId) && scenarios.FirstOrDefault(s => Id(s) == phaseId) is null)
        { completed(new(false, "Unknown Dragonsong phase")); return; }
        if (!OwnsCurrentSession) { completed(new(false, "Enter Dragonsong before starting")); return; }
        var selectedTargets = targets?.Select(pin => pin.Copy()).ToArray();
        var mechanic = IsMechanic(phaseId);
        // A retry keeps the chosen entry and pins. The opening owns the seed for this pull.
        RunScenarioParams Create()
        {
            IScenario run;
            if (mechanic) run = CreateMechanic(phaseId);
            else
            {
                var entry = Scenarios.First(s => Id(s) == phaseId);
                run = entry as DragonsongRun ?? new DragonsongRunFrom(entry);
            }
            if (run is DragonsongRun dragonsong)
            {
                dragonsong.ConfigureTargets(selectedTargets);
                dragonsong.EnableOpeningCountdown();
                if (!mechanic)
                    dragonsong.PhaseReached += phase =>
                    {
                        if (game.ActiveScenario == dragonsong && !game.GodMode && game.Status == SessionStatus.Running &&
                            DragonsongFight.Of(game.World) != null) progress.Record(phase, game.World.Rng.Seed);
                    };
            }
            return new(run, NpcControlService.For(game).CreateLocalParty(selectedDsr90: true), PracticeStrategyRuntime.DragonsongAi(run), 0, seed);
        }
        game.SelectPractice(Create, error =>
        {
            if (error == null) lastPhaseId = phaseId;
            var name = mechanic ? MechanicLabel(phaseId) : scenarios.First(s => Id(s) == phaseId).DisplayName();
            completed(new(error == null, error ?? (game.Opening != null ? "已就位，請在遊戲內點選倒計時。" : "Started " + name)));
        }, rerollOnRetry);
    }

    public void Restart(int seed, Action<ControlOutcome> completed) => Start(lastPhaseId, seed, completed);
    internal void Restart(int seed, DragonsongTarget[]? targets, Action<ControlOutcome> completed, bool rerollOnRetry = false) =>
        Start(lastPhaseId, seed, targets, completed, rerollOnRetry);
    public void Jump(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, completed);
}
