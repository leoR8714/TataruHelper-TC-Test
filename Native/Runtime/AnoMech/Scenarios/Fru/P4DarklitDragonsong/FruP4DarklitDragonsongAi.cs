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

public sealed class FruP4DarklitDragonsongAi(bool playerBaitsSomberDance) : IFruDarklitAi
{
    public string Name => playerBaitsSomberDance ? "國服 · 翻花繩（玩家坦克引導真夜舞踏）" : "國服 · 翻花繩";
    public string Group => "CN";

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
        var initial = Rectangles(state);
        swapped = FlipChainsAndWater(state, initial);
        somberTank = ChooseSomberTank();
        var ai = new AiManager(world);
        float When(float at) => MathF.Max(0f, at - state.ClockSkip);
        world.Teaching.Explain(When(14.5f), ChainsAt - 14.5f, "光與暗的龍詩 · 雙橫排", "北排 MT ST H1 H2，南排 D1 D2 D3 D4。", role =>
            $"你在{(role.IsDps() ? "南" : "北")}排從西數第 {(int)role % 4 + 1} 位。");
        world.Teaching.Explain(When(ChainsAt), 11.2f, "光與暗的龍詩 · 翻花繩", "蝴蝶結不換，矩形左列換，沙漏右上和左下換。", role =>
        {
            var index = Index(role);
            var half = North(role) ? "北" : "南";
            var side = index % 4 is 0 or 3 ? "左" : "右";
            if (index < 4)
            {
                string shape = initial[0] != swapped[0] ? "矩形，左列上下換" :
                    initial[1] != swapped[1] ? "沙漏，右上左下換" : "蝴蝶結，有線位不換";
                string swap = initial[index] == role ? "你留原位" : $"你與 {SeatName(initial[index])} 換位";
                return $"有線是{shape}。{swap}，踩{half}塔{side}側。";
            }
            string balance = initial[index] != role ? $"兩水同側，你與同列的 {SeatName(initial[index])} 換位，讓南北各一水" :
                Array.IndexOf(initial, state.FreeWater) != Index(state.FreeWater) ? "兩水同側，由帶水的無線列換位，你留原位" : "南北各一水，無需換位";
            return $"無線，{balance}。在{half}半場{side}側靠中引扇形。";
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
        world.Teaching.Explain(When(50.15f), 10.9f, "死亡輪迴 · 四四分攤", "本輪兩邊各四人，時間結晶後再用一七分攤。", role =>
            FruPositioning.AkhMornLightParty(role).X < 0 ? "西側與 MT、H1、D1、D3 一組。" : "東側與 ST、H2、D2、D4 一組。");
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

    public void RegroupScholarAfterSomberDance(Vector3 oraclePosition)
    {
        if (world.Party.Get(PartyRole.ShieldHealer)?.Proxy?.ClassJob != 28) return;
        // 6MaK1w4hXbt3cZvQ/6, packets 49004 and 49025: Art of War II hit both originals
        // from 1.1 to 1.5y off center on the Oracle's side after the nearest-tank snapshot.
        const float offset = 1.25f;
        var spot = oraclePosition.LengthSquared() > offset * offset ? Vector3.Normalize(oraclePosition) * offset : oraclePosition;
        new FruPositioning(world).Move(_ => spot, role => role == PartyRole.ShieldHealer);
    }

    internal static PartyRole[] Rectangles(FruP4DarklitDragonsongState state)
    {
        var chained = Enumerable.Range(0, 4).Select(i => state.ChainLink(i).Item1).Order().ToArray();
        var free = Enum.GetValues<PartyRole>().Except(chained).ToArray();
        return [chained[0], chained[1], chained[3], chained[2], free[0], free[1], free[3], free[2]];
    }

    internal static PartyRole[] FlipChainsAndWater(FruP4DarklitDragonsongState state, PartyRole[] initial)
    {
        var after = initial.ToArray();
        bool Linked(PartyRole a, PartyRole b) => Enumerable.Range(0, 4).Any(i =>
            state.ChainLink(i) == (a, b) || state.ChainLink(i) == (b, a));
        if (Linked(initial[0], initial[1]))
        {
            int upper = Linked(initial[0], initial[3]) ? 0 : 1;
            (after[upper], after[3]) = (after[3], after[upper]);
        }
        var water = Array.IndexOf(after, state.FreeWater);
        if ((Array.IndexOf(after, state.TetherWater) < 2) == (water < 6))
            (after[water], after[11 - water]) = (after[11 - water], after[water]);
        return after;
    }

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

    private static Vector3? Lineup(PartyRole role) => new(((int)role % 4 - 1.5f) * 3.5f, 0, role.IsDps() ? 5 : -3);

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

    private static Vector3? AkhMorn(PartyRole role) => FruPositioning.AkhMornLightParty(role);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
