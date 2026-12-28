using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Control;
using AnoMech.Core.Combat;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Top.P1;
using AnoMech.Scenarios.Top.P5;
using Moniqi.Control.Protocol;

namespace AnoMech.Scenarios.Top;

// Keep each route explicit. Restart always returns to the selected opening,
// including after an in-place phase change.
internal sealed class TopControlDuty(Game game, uint? openingHealth = null) : IControlDuty
{
    internal const string Opening = "TopRun.P1.ProgramLoop";
    internal const string StackChasesFire = "TopRun.P1.StackChasesFire";
    internal const string FireChasesStack = "TopRun.P1.FireChasesStack";
    internal const string PantokratorStack = "TopRun.P1.Pantokrator.StackChasesFire";
    internal const string PantokratorFire = "TopRun.P1.Pantokrator.FireChasesStack";
    internal const string Twins = "TopRun.P2.Firewall";
    internal const string Intermission = "TopRun.P3.Intermission";
    internal const string HelloWorld = "TopRun.P3.HelloWorld";
    internal const string Monitors = "TopRun.P3.Monitors";
    internal const string P4 = "TopRun.P4.WaveCannons";
    internal const string P5 = "TopRun.P5.Dynamis";
    internal const string P6 = "TopRun.P6.AlphaOmega";
    internal bool Numerical => openingHealth is > 0;
    private string Scope => Numerical
        ? "本地練習，90 級裝等 635，無食物。選「P1 從頭」可連續打到 P6。P3 固定小電視。P5 可整段或單練，倒計時前可在遊戲內選原打法或莫靈喵＋莫古力無腦塔。P6 單練預置三層潛能量和三格極限槽。"
        : "本地機制練習。P1 至 P6 可分開練習，P5 可單練任意一運。P6 單練預置三層潛能量和三格極限槽。";
    private TopRun? Selected => (game.ActiveScenario ?? game.Opening?.Parameters.Scenario) as TopRun;

    public bool OwnsCurrentSession => game.Zone == TopZone.Instance && game.Mode == SessionMode.Local &&
        (game.ActiveScenario ?? game.Opening?.Parameters.Scenario) is null or TopRun;
    public string CurrentPhaseId => !OwnsCurrentSession || Selected is not { } run ? "" :
        run.Phase == TopZone.P6 ? P6 :
        run.Phase == TopZone.P5 ? run.P5Practice?.Id ?? P5 :
        run.Phase == TopZone.P4 ? P4 : run.Monitors != null ? Monitors : run.Intermission != null ? Intermission :
        run.Phase == TopZone.P3 && run.Boss != null ? HelloWorld : run.InTwins ? Twins : OpeningId(run);

    private static string OpeningId(TopRun run) => run.P5Practice is { } practice ? practice.Id :
        run.Checkpoint == TopCheckpoint.P6 ? P6 :
        run.Checkpoint == TopCheckpoint.P5 ? P5 :
        run.Checkpoint == TopCheckpoint.P4 ? P4 :
        run.Checkpoint == TopCheckpoint.Monitors ? Monitors :
        run.Checkpoint == TopCheckpoint.HelloWorld ? HelloWorld :
        run.Checkpoint == TopCheckpoint.Intermission ? Intermission :
        run.StartsAtTwins ? Twins : run.Route switch
    {
        TopRoute.StackChasesFire => run.StartsAtPantokrator ? PantokratorStack : StackChasesFire,
        TopRoute.FireChasesStack => run.StartsAtPantokrator ? PantokratorFire : FireChasesStack,
        _ => Opening
    };

    private TopRun? CreateRun(string id) => CreateRun(id, openingHealth);
    internal static TopRun? CreateRun(string id, uint? openingHealth, bool room = false)
    {
        _ = room;
        TopRun Start(TopRoute? route = null, bool pantokrator = false, bool twins = false, TopCheckpoint checkpoint = TopCheckpoint.Opening)
            => new(openingHealth, route, pantokrator, twins, checkpoint);
        return id switch
        {
            Opening => Start(),
            StackChasesFire => Start(TopRoute.StackChasesFire),
            FireChasesStack => Start(TopRoute.FireChasesStack),
            PantokratorStack => Start(TopRoute.StackChasesFire, pantokrator: true),
            PantokratorFire => Start(TopRoute.FireChasesStack, pantokrator: true),
            Twins => Start(twins: true),
            Intermission => Start(checkpoint: TopCheckpoint.Intermission),
            HelloWorld => Start(checkpoint: TopCheckpoint.HelloWorld),
            Monitors => Start(checkpoint: TopCheckpoint.Monitors),
            P4 => Start(checkpoint: TopCheckpoint.P4),
            P5 => Start(checkpoint: TopCheckpoint.P5),
            P6 => Start(checkpoint: TopCheckpoint.P6),
            _ when TopP5Practice.All.FirstOrDefault(p => p.Id == id) is { } practice => Start(checkpoint: practice.Checkpoint),
            _ => null
        };
    }

    public DutyInfo Describe() => new()
    {
        id = "top", name = "歐米茄絕境驗證戰", available = true, validation = Scope,
        phases = Entries(Scope)
    };

    internal static PhaseInfo[] Entries(string scope)
    {
        PhaseInfo Entry(string id, string name, string strategy = "莫古力") =>
            new() { id = id, name = name, strategy = strategy, available = true, validation = scope };
        return
        [
            Entry(Opening, "P1 循環程序 · 單練"),
            Entry(StackChasesFire, "P1 從頭 · 分攤追火", "莫古力 · 分攤追火"),
            Entry(FireChasesStack, "P1 從頭 · 火追分攤", "莫古力 · 火追分攤"),
            Entry(PantokratorStack, "P1 全能之主 · 分攤追火", "莫古力 · 分攤追火"),
            Entry(PantokratorFire, "P1 全能之主 · 火追分攤", "莫古力 · 火追分攤"),
            Entry(Twins, "P2 雙體 · 防禦程序至二運"),
            Entry(Intermission, "P3 轉場 · 狙擊式波動炮"),
            Entry(HelloWorld, "P3 你好，世界"),
            Entry(Monitors, "P3 探測式波動炮 · 固定小電視", "莫古力 · 固定小電視"),
            Entry(P4, "P4 八方向波動炮", "莫古力 · P4 八方向炮"),
            Entry(P5, "P5 德爾塔至盲信", "原打法（近禁 1、遠禁 2，二三運 Standard）或莫靈喵＋莫古力無腦塔"),
            .. TopP5Practice.All.Select(p => Entry(p.Id, p.Name, "原打法（" + p.Strategy + "）或莫靈喵＋莫古力無腦塔")),
            Entry(P6, "P6 宇宙記憶至最終狂暴", "莫古力八方 · 流星 MT 與 D3 換位 · Standard 極限技")
        ];
    }

    public void Enter(Action<ControlOutcome> completed) => Enter(Opening, completed);

    internal static uint[] PartyJobs(Game game, uint job)
    {
        var seats = NpcControlService.For(game).CreateLocalParty().Roster(job);
        if (seats.Count != 8 || seats.Count(s => s is PlayerSlot) != 1)
            throw new InvalidOperationException("絕歐練習需要八人固定隊伍。");
        return seats.Select(s => s switch
        {
            PlayerSlot => job,
            BotSlot bot => (uint)bot.Preset.ClassJob,
            _ => throw new InvalidOperationException("絕歐本地隊伍尚未就緒。")
        }).ToArray();
    }

    public CombatEquipment90? PracticeEquipment(uint job) =>
        Numerical ? CombatGear635.For(job, PartyJobs(game, job)) : null;

    internal static bool Matches(CombatEquipment90? gear, uint job, IReadOnlyList<uint> party) =>
        gear is { Sync: CombatJobSync.Level90Item635V1 } && gear.Practice.JobId == job &&
        gear.ConfiguredPartyJobs?.SequenceEqual(party) == true;

    public void Enter(string phaseId, Action<ControlOutcome> completed)
    {
        if (string.IsNullOrEmpty(phaseId)) phaseId = Opening;
        if (CreateRun(phaseId) is not { } run) { completed(new(false, "未開放的絕歐練習起點。")); return; }
        if (OwnsCurrentSession && game.ZoneReady) { completed(new(true, "已進入絕歐場地。")); return; }
        game.EnterPractice(run.Phase, error => completed(new(error == null, error ?? "已進入絕歐場地。")));
    }

    public void Start(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, completed, seed == 0);

    internal void Start(string? phaseId, int seed, Action<ControlOutcome> completed, bool rerollOnRetry)
    {
        phaseId ??= Selected is { } selected ? OpeningId(selected) : "";
        if (CreateRun(phaseId) is not { } run) { completed(new(false, "未開放的絕歐練習起點。")); return; }
        if (!OwnsCurrentSession || !game.ZoneReady) { completed(new(false, "請先進入絕歐場地。")); return; }
        var openingSeed = Game.ResolvePracticeSeed(seed);
        RunScenarioParams Create()
        {
            var next = CreateRun(phaseId)!;
            if (Numerical && Plugin.Config?.TopP5Mlm == true) next.PrepareP5Strategy(TopP5Strategy.Mlm);
            return new(next, new Party(NpcControlService.For(game).CreateLocalParty()), 0, 0, openingSeed);
        }
        game.SelectPractice(Create, error => completed(new(error == null, error ??
            (game.Opening == null ? $"已開始{run.Name}。" : "隊伍已就位，確認後開戰。"))), rerollOnRetry || seed == 0);
    }

    public void Restart(int seed, Action<ControlOutcome> completed) =>
        Start(Selected is { } run ? OpeningId(run) : "", seed, completed);
    public void Jump(string phaseId, int seed, Action<ControlOutcome> completed) => Start(phaseId, seed, completed);

    internal bool SelectP5Strategy(TopP5Strategy strategy)
    {
        if (!Numerical || !OwnsCurrentSession || !game.ZoneReady || game.ActiveScenario != null ||
            game.Opening?.Requested == true || strategy is not (TopP5Strategy.Standard or TopP5Strategy.Mlm)) return false;
        Selected?.PrepareP5Strategy(strategy);
        Plugin.Config.TopP5Mlm = strategy == TopP5Strategy.Mlm;
        return true;
    }

    private sealed class Party(IPartyProvider selected) : IPartyProvider
    {
        public byte? ActionLevelCap => TopConstants.Level;
        public int DancePartnerSeat => selected.DancePartnerSeat;
        public IReadOnlyList<PartySlot?> Roster(uint playerJob) => selected.Roster(playerJob);
    }
}
