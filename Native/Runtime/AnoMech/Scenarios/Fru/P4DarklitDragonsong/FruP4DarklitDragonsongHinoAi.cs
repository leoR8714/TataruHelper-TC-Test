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
        world.Teaching.Explain(14.5f, ChainsAt - 14.5f, "光與暗的龍詩 · 雙橫排", "北排 MT ST H1 H2，南排 D1 D2 D3 D4。", role =>
            $"你在{(role.IsDps() ? "南" : "北")}排從西數第 {(int)role % 4 + 1} 位。");
        world.Teaching.Explain(ChainsAt, 11.2f, "光與暗的龍詩 · 翻花繩", "連線治療留北。連到治療的人去南，有線但沒連治療的人去北。矩形讓坦克與最東的連線輸出換位，沙漏讓坦克與最西的連線輸出換位。兩水同側時，水與對位換邊。無線的人引導扇形。", role =>
        {
            var index = Index(role);
            var half = North(role) ? "北" : "南";
            if (index < 4)
                return $"你踩{half}塔。連線治療在北，連到治療的人在南。";
            return $"你沒有連線，在{half}半場靠中引導扇形。";
        });
        world.Teaching.Explain(33.1f, 2.55f, "光與暗的龍詩 · 碎靈一擊", "兩塔散開，無線向外。", role =>
            $"向{(North(role) ? "北" : "南")}{(Index(role) % 4 is 0 or 3 ? "偏西" : "偏東")}散開，避開北側水晶。");
        world.Teaching.Explain(35.65f, 4.5f, "光與暗的龍詩 · 黑暗之水", "兩組各一人帶水。", role =>
            (state.Waters.Contains(role) ? "你帶水，" : "你參加分攤，") +
            $"{(state.EastWing ? "東" : "西")}側有翼擊，隨{(North(role) ? "北" : "南")}組去{(state.EastWing ? "西" : "東")}側四人分攤。");
        world.Teaching.Explain(40.55f, 6.5f, "光與暗的龍詩 · 真夜舞踏", "先點最遠，再點最近，兩跳都有範圍傷害。", role =>
            role == somberTank
                ? $"去{(baitEast ? "東" : "西")}側場邊引最遠，第一跳後貼到首領外側引最近，提前安排無敵。"
                : $"隨{(North(role) ? "北" : "南")}組靠中線，避開 {SeatName(somberTank)} 的兩次範圍死刑。");
        world.Teaching.Explain(50.15f, 10.9f, "死亡輪迴 · 四四分攤", "本輪兩邊各四人，時間結晶後再用一七分攤。", role =>
            FruPositioning.AkhMornLightParty(role).X < 0 ? "西側與 MT、H1、D1、D3 一組。" : "東側與 ST、H2、D2、D4 一組。");
        if (encounterOpening)
            ai.Move(6.65f, () => ByRole(_ => Vector3.Zero), jitter: 0f);
        else
        {
            ai.Move(2f, () => ByRole(Middle), arrivalTime: 6.6f);
            ai.Move(6.65f, () => ByRole(OpeningSpread), arrivalTime: 8.8f);
        }
        ai.Move(14.5f, () => ByRole(Lineup), arrivalTime: ChainsAt, jitter: 0, precise: true,
            castWindowEnd: member => encounterOpening && FruPositioning.CanTimeRecordedCast(world, member) ? ChainsAt : null);
        ai.Move(ChainsAt + .05f, () => ByRole(role => Bowtie(role, initial)), jitter: 0, precise: true);
        ai.Move(24.2f, () => ByRole(role => Bowtie(role, swapped)), jitter: 0, precise: true);
        ai.Move(33.1f, () => ByRole(SpiritTakerSpread), arrivalTime: 35.6f, jitter: 0, precise: true);
        ai.Move(35.65f, () => ByRole(WaterStack), arrivalTime: 40f);
        world.Events.Add(40.5f, BaitSomberDanceAwayFromOracle);
        ai.Move(40.6f, () => ByRole(role => role == somberTank ? FromSim(0, baitEast ? 43 : -43) : null), arrivalTime: 43.8f);
        ai.Move(42.4f, () => ByRole(role => role == somberTank ? null : DanceParty(role)), arrivalTime: 43.8f);
        ai.Move(45f, () => ByRole(role => role == somberTank ? JustPastOracleFromCenter() : null), jitter: 0f, arrivalTime: 47f);
        ai.Move(50.15f, () => ByRole(AkhMorn), arrivalTime: 57.7f);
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

    // Nukemaru: tethered healer stays north; tethered to a healer goes south; tethered but not to a healer goes north.
    // Box swaps the tank with the east-most tethered DPS. Hourglass swaps the tank with the west-most tethered DPS.
    // If both DPS tethers started on the same east/west side, D2 and D3 swap. Same-side waters swap before towers.
    internal static PartyRole[] NukemaruOrder(FruP4DarklitDragonsongState state, bool adjusted)
    {
        var chained = Enumerable.Range(0, 4).Select(i => state.ChainLink(i).Item1).Distinct().ToArray();
        var healer = chained.First(role => role is PartyRole.RegenHealer or PartyRole.ShieldHealer);
        var tank = chained.First(role => role.IsTank());
        bool Linked(PartyRole a, PartyRole b) => Enumerable.Range(0, 4).Any(i =>
            state.ChainLink(i) == (a, b) || state.ChainLink(i) == (b, a));
        bool NorthChained(PartyRole role) => role == healer || !Linked(role, healer);
        float StartX(PartyRole role) => ((int)role % 4 - 1.5f) * 3.5f;

        var side = Enum.GetValues<PartyRole>().ToDictionary(role => role, role =>
            chained.Contains(role) ? NorthChained(role) : !role.IsDps());
        if (adjusted && Linked(healer, tank))
        {
            var tetheredDps = chained.Where(role => role.IsDps()).OrderBy(StartX).ToArray();
            var northNow = chained.Where(role => side[role]).OrderBy(StartX).ToArray();
            var southNow = chained.Where(role => !side[role]).OrderBy(StartX).ToArray();
            bool crossed = northNow.Length == 2 && southNow.Length == 2 &&
                Math.Sign(StartX(northNow[0]) - StartX(southNow[0])) != Math.Sign(StartX(northNow[1]) - StartX(southNow[1]));
            var swapDps = crossed ? tetheredDps[0] : tetheredDps[^1];
            (side[tank], side[swapDps]) = (side[swapDps], side[tank]);
        }
        if (adjusted)
        {
            var tetheredDps = chained.Where(role => role.IsDps()).ToArray();
            if (tetheredDps.Length == 2 && Math.Sign(StartX(tetheredDps[0])) == Math.Sign(StartX(tetheredDps[1])))
            {
                side[PartyRole.MeleeDpsB] = !side[PartyRole.MeleeDpsB];
                side[PartyRole.PhysRangedDps] = !side[PartyRole.PhysRangedDps];
            }
            if (side[state.TetherWater] == side[state.FreeWater])
            {
                var mover = chained.Contains(state.FreeWater) ? state.TetherWater : state.FreeWater;
                var partner = Enum.GetValues<PartyRole>()
                    .Where(role => side[role] != side[mover])
                    .OrderBy(role => Math.Abs(StartX(role) - StartX(mover)))
                    .First();
                side[mover] = !side[mover];
                side[partner] = !side[partner];
            }
        }

        PartyRole[] Half(bool north, bool tethered) => Enum.GetValues<PartyRole>()
            .Where(role => side[role] == north && chained.Contains(role) == tethered)
            .OrderBy(StartX).ToArray();
        var northTether = Half(true, true);
        var southTether = Half(false, true);
        var northFree = Half(true, false);
        var southFree = Half(false, false);
        // Towers need two tethered players on each side. If a side swap unbalanced them, move the outermost extra across.
        void Balance(ref PartyRole[] tetherNorth, ref PartyRole[] tetherSouth)
        {
            while (tetherNorth.Length > 2)
            {
                var move = tetherNorth[^1];
                side[move] = false;
                tetherNorth = Half(true, true);
                tetherSouth = Half(false, true);
            }
            while (tetherSouth.Length > 2)
            {
                var move = tetherSouth[0];
                side[move] = true;
                tetherNorth = Half(true, true);
                tetherSouth = Half(false, true);
            }
        }
        Balance(ref northTether, ref southTether);
        northFree = Half(true, false);
        southFree = Half(false, false);
        return [northTether[0], northTether[1], southTether[0], southTether[1], northFree[0], northFree[1], southFree[0], southFree[1]];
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
