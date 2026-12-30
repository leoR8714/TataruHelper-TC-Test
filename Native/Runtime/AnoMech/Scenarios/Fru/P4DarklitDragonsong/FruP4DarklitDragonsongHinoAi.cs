using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.Encounter;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongState;

using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public sealed class FruP4DarklitDragonsongHinoAi(bool playerBaitsSomberDance = false) : IFruDarklitAi
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private const float S = 1f / 2.358f;

    private FruP4DarklitDragonsongState state = null!;
    private SimWorld world = null!;
    private PartyRole[] swapped = [];
    private PartyRole somberTank;
    private bool baitEast;

    public void Run(FruP4DarklitDragonsongState stateParam, SimWorld worldParam)
        => Run(stateParam, worldParam, encounterOpening: false);

    public void Run(FruP4DarklitDragonsongState stateParam, SimWorld worldParam, bool encounterOpening)
    {
        state = stateParam;
        world = worldParam;
        var initial = NukemaruOrder(state, adjusted: false);
        swapped = NukemaruOrder(state, adjusted: true);
        somberTank = ChooseSomberTank();
        var ai = new AiManager(world);
        float When(float at) => MathF.Max(0f, at - state.ClockSkip);
        world.Teaching.Explain(When(14.5f), ChainsAt - 14.5f, "光與暗的龍詩 · 雙橫排", "北排由西向東 H1 H2 MT ST，南排 D1 D2 D3 D4。", role =>
            $"你在{(role.IsDps() ? "南" : "北")}排從西數第 {LineupColumn(role) + 1} 位。");
        world.Teaching.Explain(When(ChainsAt), 11.2f, "光與暗的龍詩 · 翻花繩", "日服翻繩。方形換右側，右上與右下互換。沙漏換副斜向，右上與左下互換。兩水同側時，無線水與同側南北互換。", role =>
        {
            var index = Index(role);
            var half = North(role) ? "北" : "南";
            if (index < 4)
                return $"你踩{half}塔。連線治療在北，連到治療的人在南。";
            return $"你沒有連線，在{half}半場靠中引導扇形。";
        });
        world.Teaching.Explain(When(33.1f), 2.55f, "光與暗的龍詩 · 碎靈一擊", "兩塔散開，無線向外。", role =>
            $"向{(North(role) ? "北" : "南")}{(Index(role) % 4 is 0 or 3 ? "偏西" : "偏東")}散開，避開北側水晶。");
        world.Teaching.Explain(When(35.65f), 4.5f, "光與暗的龍詩 · 黑暗之水", "兩組各一人帶水。", role =>
            (state.Waters.Contains(role) ? "你帶水，" : "你參加分攤，") +
            $"{(state.EastWing ? "東" : "西")}側有翼擊，隨{(North(role) ? "北" : "南")}組去{(state.EastWing ? "西" : "東")}側四人分攤。");
        world.Teaching.Explain(When(40.55f), 6.5f, "光與暗的龍詩 · 真夜舞踏", "先點最遠，再點最近，兩跳都有範圍傷害。", role =>
            role == somberTank
                ? $"去{(baitEast ? "東" : "西")}側場邊引最遠，第一跳後貼到首領外側引最近，提前安排無敵。"
                : $"隨{(North(role) ? "北" : "南")}組靠中線，避開 {SeatName(somberTank)} 的兩次範圍死刑。");
        world.Teaching.Explain(When(50.15f), 10.9f, "死亡輪迴 · 一七分攤", "MT 去 B 點單吃，其餘七人在場中分攤；時間結晶結尾改為 ST 去 D 點單吃。", role =>
            role == PartyRole.MainTank ? "去 B 點單吃，第四次判定後立刻回場中分攤無盡頓悟。單吃前把留下的減傷全開。" : "去場正中與其餘六人重疊分攤。");
        world.Events.Add(When(57.7f), () => HoldSolo(world, PartyRole.MainTank, FruHinoAkhMornPositions.SoloMainTank, 3.45f));
        ai.Move(When(61.2f), () => ByRole(role => role == PartyRole.MainTank ? FruHinoAkhMornPositions.CenterStack : null),
            arrivalTime: When(65.6f), jitter: 0, precise: true);
        if (state.ClockSkip == 0f)
        {
            if (encounterOpening)
                ai.Move(6.65f, () => ByRole(_ => Vector3.Zero), jitter: 0f);
            else
            {
                ai.Move(2f, () => ByRole(Middle), arrivalTime: 6.6f);
                ai.Move(6.65f, () => ByRole(OpeningSpread), arrivalTime: 8.8f);
            }
        }
        ai.Move(When(14.5f), () => ByRole(Lineup), arrivalTime: When(ChainsAt), jitter: 0, precise: true,
            castWindowEnd: member => encounterOpening && FruPositioning.CanTimeRecordedCast(world, member) ? When(ChainsAt) : null);
        ai.Move(When(ChainsAt + .05f), () => ByRole(role => Bowtie(role, initial)), jitter: 0, precise: true);
        ai.Move(When(24.2f), () => ByRole(role => Bowtie(role, swapped)), jitter: 0, precise: true);
        ai.Move(When(33.1f), () => ByRole(SpiritTakerSpread), arrivalTime: When(35.6f), jitter: 0, precise: true);
        ai.Move(When(35.65f), () => ByRole(WaterStack), arrivalTime: When(40f));
        world.Events.Add(When(40.5f), BaitSomberDanceAwayFromOracle);
        ai.Move(When(40.6f), () => ByRole(role => role == somberTank ? FromSim(0, baitEast ? 43 : -43) : null), arrivalTime: When(43.8f));
        ai.Move(When(42.4f), () => ByRole(role => role == somberTank ? null : DanceParty(role)), arrivalTime: When(43.8f));
        ai.Move(When(45f), () => ByRole(role => role == somberTank ? JustPastOracleFromCenter() : null), jitter: 0f, arrivalTime: When(47f));
        ai.Move(When(50.15f), () => ByRole(AkhMorn), arrivalTime: When(57.7f));
    }

    private static void HoldSolo(SimWorld world, PartyRole role, Vector3 spot, float seconds)
    {
        var until = world.Events.Elapsed + seconds;
        void Tick()
        {
            if (world.Events.Elapsed >= until) return;
            if (world.Party.Get(role) is { } tank && tank.IsAlive() && world.Party.IsBotDriven(tank))
            {
                tank.SetPosition(spot);
                tank.MovePreciselyTo(spot);
            }
            world.Events.Add(.05f, Tick);
        }
        Tick();
    }

    public void RegroupScholarAfterSomberDance(Vector3 oraclePosition)
    {
        if (world.Party.Get(PartyRole.ShieldHealer)?.Proxy?.ClassJob != 28) return;
        // 6MaK1w4hXbt3cZvQ/6, packets 49004 and 49025: Art of War II hit both originals
        // from 1.1 to 1.5y off center on the Oracle's side after the nearest-tank snapshot.
        const float offset = 1.25f;
        var spot = oraclePosition.LengthSquared() > offset * offset ? Vector3.Normalize(oraclePosition) * offset : oraclePosition;
        new FruPositioning(world).Move(_ => spot, role => role == PartyRole.ShieldHealer);
    }

    internal static PartyRole[] Rectangles(FruP4DarklitDragonsongState state) => NukemaruOrder(state, adjusted: false);

    internal static PartyRole[] FlipChainsAndWater(FruP4DarklitDragonsongState state, PartyRole[] initial) => NukemaruOrder(state, adjusted: true);

    // RopeHTMR. Square right swaps the right pair. Hourglass anti swaps upper-right with lower-left.
    // The opening bowtie uses the same quadrant map before the later water check.
    internal static PartyRole[] NukemaruOrder(FruP4DarklitDragonsongState state, bool adjusted)
    {
        var cycle = Enumerable.Range(0, 4).Select(i => state.ChainLink(i).Item1).ToArray();
        var anchor = cycle.OrderBy(Priority).First();
        int offset = Array.IndexOf(cycle, anchor);
        var ring = Enumerable.Range(0, 4).Select(i => cycle[(offset + i) % 4]).ToArray();
        if (Priority(ring[1]) > Priority(ring[3]))
            ring = [ring[0], ring[3], ring[2], ring[1]];
        int[] mapping = Priority(ring[1]) > Priority(ring[2]) ? [0, 2, 1, 3]
            : Priority(ring[2]) > Priority(ring[3]) ? [0, 2, 3, 1]
            : [0, 2, 1, 3];
        var soakers = mapping.Select(i => ring[i]).ToArray();
        var lineup = Enum.GetValues<PartyRole>().OrderBy(Priority).ToArray();
        var baiters = lineup.Where(role => !cycle.Contains(role)).ToArray();
        if (adjusted)
        {
            int waterQuadrant = Array.IndexOf(baiters, state.FreeWater);
            if ((Array.IndexOf(soakers, state.TetherWater) < 2) == (waterQuadrant < 2))
                (baiters[waterQuadrant], baiters[waterQuadrant ^ 2]) = (baiters[waterQuadrant ^ 2], baiters[waterQuadrant]);
        }
        // Patch quadrant 2 is south-west and quadrant 3 is south-east. Plugin index 2 is south-east.
        return [soakers[0], soakers[1], soakers[3], soakers[2], baiters[0], baiters[1], baiters[3], baiters[2]];
    }

    private static int Priority(PartyRole role) => role switch
    {
        PartyRole.RegenHealer => 0, PartyRole.ShieldHealer => 1, PartyRole.MainTank => 2, PartyRole.OffTank => 3,
        PartyRole.MeleeDpsA => 4, PartyRole.MeleeDpsB => 5, PartyRole.PhysRangedDps => 6, _ => 7,
    };

    private static int LineupColumn(PartyRole role) => role.IsDps() ? (int)role - 4 : Priority(role);

    private PartyRole ChooseSomberTank()
    {
        var player = world.Party.PlayerRole;
        if (playerBaitsSomberDance && player.IsTank()) return player;
        return PartyRole.MainTank;
    }

    private Vector3 OraclePosition()
        => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP4)?.Position ?? Vector3.Zero;

    private Vector3 JustPastOracleFromCenter()
    {
        var oracle = OraclePosition();
        return oracle.LengthSquared() > 0.01f ? oracle + Vector3.Normalize(oracle) * 2f : oracle;
    }

    private void BaitSomberDanceAwayFromOracle()
    {
        var x = OraclePosition().X;
        baitEast = x < -4f * S || MathF.Abs(x) < 4f * S && state.EastWing;
    }

    private static Vector3 FromSim(float north, float east) => new(east * S, 0, -north * S);

    private static Vector3 Quadrant(int index, float north, float east)
        => FromSim(index % 4 < 2 ? north : -north, index % 4 is 1 or 2 ? east : -east);

    private int Index(PartyRole role) => Array.IndexOf(swapped, role);
    private bool North(PartyRole role) => Index(role) % 4 < 2;

    private static Vector3? Middle(PartyRole role) => FromSim((int)role % 2 * 0.3f, (int)role * 0.08f);

    private static Vector3? OpeningSpread(PartyRole role) => role switch
    {
        PartyRole.MainTank => FromSim(16.4f, 10.1f),
        PartyRole.OffTank => FromSim(10.1f, 16.4f),
        PartyRole.RegenHealer => FromSim(10.1f, -16.4f),
        PartyRole.ShieldHealer => FromSim(16.4f, -10.1f),
        PartyRole.MeleeDpsA => FromSim(-16.4f, 10.1f),
        PartyRole.MeleeDpsB => FromSim(-10.1f, 16.4f),
        PartyRole.PhysRangedDps => FromSim(-10.1f, -16.4f),
        _ => FromSim(-16.4f, -10.1f),
    };

    private static Vector3? Lineup(PartyRole role) => new((LineupColumn(role) - 1.5f) * 3.5f, 0, role.IsDps() ? 5 : -3);

    private static Vector3? Bowtie(PartyRole role, PartyRole[] order)
    {
        var index = Array.IndexOf(order, role);
        return index < 4 ? Quadrant(index, 19, 5.2f) : Quadrant(index, 6.7f, 14.6f);
    }

    private Vector3? SpiritTakerSpread(PartyRole role)
    {
        var index = Index(role);
        var side = index % 4 is 0 or 3 ? -1 : 1;
        if (index < 4) return North(role) ? new(side * 5.6f, 0, -6) : new(side * 5f, 0, 10);
        return new(side * 12, 0, North(role) ? -2 : 6);
    }

    private Vector3? WaterStack(PartyRole role)
        => FromSim(North(role) ? 17.3f : -17.3f, state.EastWing ? -15.5f : 15.5f) + Middle(role)!.Value * 0.3f;

    private Vector3? DanceParty(PartyRole role) => FromSim(North(role) ? 15 : -15, 0) + Middle(role)!.Value * 0.3f;

    private static Vector3? AkhMorn(PartyRole role) => FruHinoAkhMornPositions.DarklitAkhMorn(role);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
