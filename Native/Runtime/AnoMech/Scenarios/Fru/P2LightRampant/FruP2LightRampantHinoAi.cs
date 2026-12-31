using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public sealed class FruP2LightRampantHinoAi : IScenarioAi<FruP2LightRampantState>
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private const float S = 1f / 2.358f;
    // JP 4A1: 1 is north-east, 2 south-east, 3 south-west, 4 north-west.
    private static readonly string[] TowerNames = ["4（西北）", "C（正南）", "1（東北）", "3（西南）", "A（正北）", "2（東南）"];
    private static readonly string[] ClockNames = ["北", "南", "西", "東", "西南", "東南", "西北", "東北"];

    private FruP2LightRampantState state = null!;
    private SimWorld world = null!;

    public void Run(FruP2LightRampantState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        var ai = new AiManager(world);
        world.Teaching.Explain(3f, 5.75f, "光之失控 · 雙橫排", "沿目標圈站兩排，北排 H1 H2 MT ST，南排 D1 D2 D3 D4。", role =>
            $"你在{(role.IsDps() ? "南" : "北")}排從西數第 {RowColumn(role) + 1} 位。兩名光錘同在北列時 D4 去北列東端，同在南列時 ST 去南列東端。");
        world.Teaching.Explain(8.75f, PowerfulLightAt - 8.75f, "光之失控 · 正六芒星",
            "塔號北列西到東 1、2、3，南列西到東 6、5、4。固定 2 與 5、4 與 6 互換（153/426）。", Assignment);
        world.Teaching.Explain(PowerfulLightAt, 30.52f - PowerfulLightAt, "光之失控 · 光球", "分攤結束後，沿場邊躲兩輪光球。", role =>
        {
            var first = state.NorthOrbsFirst ? "正北球先炸，" : "正南球先炸，";
            if (NorthSide(role)) return first + (state.NorthOrbsFirst ? "東北側先靠東，再靠北。" : "東北側先靠北，再靠東。");
            return first + (state.NorthOrbsFirst ? "西南側先靠西，再靠南。" : "西南側先靠南，再靠西。");
        });
        world.Teaching.Explain(30.52f, 3.33f, "光之失控 · 中央塔", "兩層進塔，其他人留在塔外。", role =>
        {
            int stacks = Stacks(role);
            return $"你有 {stacks} 層過量光，" + (stacks == 2 ? "進場中踩塔。" : "只有 2 層進塔，你在塔外等。");
        });
        world.Teaching.Explain(33.85f, 3.3f, "光之失控 · 強放逐", "雙人分攤時 DPS 找 T 奶站正點，分散時各站八方。", role =>
            !state.Pairs ? $"八人都有分散圈，去{ClockNames[(int)role]}側，別與他人重疊。" :
            (role.IsDps() != state.SupportPairs ? "你有分攤點名，" : "搭檔有分攤點名，") +
            $"和 {SeatName(BanishPartner(role))} 去{ClockNames[(int)BanishSeat(role)]}側兩人分攤。");
        world.Teaching.Explain(37.15f, 8.8f, "光之失控 · 光之海嘯", "八道扇形，減員會有人多吃一道。", role =>
            $"回到{ClockNames[(int)role]}側八方位，單獨引導扇形。");
        ai.Move(3f, () => ByRole(Preposition), jitter: 0, arrivalTime: 8.75f, precise: true);
        ai.Move(9.75f, () => ByRole(role => state.BaitsHammer(role) ? HammerSpot(role, 0) : null), jitter: 0, precise: true);
        ai.Move(10.75f, () => ByRole(role => state.BaitsHammer(role) ? null : TowerSpot(role)), jitter: 0, precise: true);
        for (var wave = 0; wave < HammerWaves - 1; wave++)
        {
            var dropped = wave + 1;
            ai.Move(HammerSnapshotAt(wave) + 0.05f, () => ByRole(role => state.BaitsHammer(role) ? HammerSpot(role, dropped) : null),
                jitter: 0f, precise: true);
        }
        ai.Move(HammerSnapshotAt(HammerWaves - 1) + 0.05f, () => ByRole(role => state.BaitsHammer(role) ? GroupSpot(role) : null),
            jitter: 0, precise: true);
        ai.Move(TowerAt + .1f, () => ByRole(LeaveTower), jitter: 0, precise: true);
        ai.Move(HammerAt(HammerWaves - 1) + .1f, () => ByRole(role => WaitsOutside(role) ? GroupSpot(role) : null),
            jitter: 0, precise: true, arrivalTime: PowerfulLightAt);
        ai.Move(PowerfulLightAt + 0.05f, () => ByRole(role => OrbSafeSpot(role, first: true)), jitter: 0f, precise: true);
        ai.Move(27.55f, () => ByRole(role => OrbSafeSpot(role, first: false)), jitter: 0f, precise: true);
        ai.Move(30.52f, () => ByRole(role => Stacks(role) == 2 ? Vector3.Zero : MiddleWait(role)), arrivalTime: 33.8f);
        ai.Move(33.85f, () => ByRole(BanishSpot), jitter: 0, arrivalTime: 37.1f, precise: true);
        ai.Move(37.15f, () => ByRole(ClockSpot), arrivalTime: 45.9f);
    }

    private string Assignment(PartyRole role)
    {
        string group = NorthSide(role) ? "北偏東" : "南偏西";
        if (state.BaitsHammer(role))
        {
            bool north = HammerNorth(role);
            return $"你引導光錘，{(north ? "1 號點（東北）" : "3 號點（西南）")}內側起跑。順時針內圈放四錘，第五錘外引，再去{group}分攤。";
        }
        int macro = MacroTower(role);
        return $"補位後踩日野塔 {macro}，分攤側跟最終塔列，去{group}。";
    }

    private static readonly PartyRole[] NorthRow =
        [PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank];
    private static readonly PartyRole[] SouthRow =
        [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];
    private static readonly int[] HammerPriority = [3, 4, 1, 2, 5, 6, 7, 8];

    private static int RowColumn(PartyRole role)
    {
        int north = Array.IndexOf(NorthRow, role);
        return north >= 0 ? north : Array.IndexOf(SouthRow, role);
    }

    private bool Adjusted()
    {
        int northBaits = NorthRow.Count(state.BaitsHammer);
        int southBaits = SouthRow.Count(state.BaitsHammer);
        return northBaits == 2 || southBaits == 2;
    }

    private List<PartyRole> Settled(bool north)
    {
        var row = (north ? NorthRow : SouthRow).Where(role => !state.BaitsHammer(role)).ToList();
        if (!Adjusted()) return row;
        if (NorthRow.Count(state.BaitsHammer) == 2)
        {
            if (north) row.Add(PartyRole.CasterDps);
            else row.Remove(PartyRole.CasterDps);
            return row;
        }
        if (north) row.Remove(PartyRole.OffTank);
        else row.Add(PartyRole.OffTank);
        return row;
    }

    private int MacroTower(PartyRole role)
    {
        var north = Settled(true);
        var south = Settled(false);
        var macro = new int[7];
        macro[1] = (int)north[0];
        macro[2] = (int)north[1];
        macro[3] = (int)north[2];
        macro[6] = (int)south[0];
        macro[5] = (int)south[1];
        macro[4] = (int)south[2];
        (macro[2], macro[5]) = (macro[5], macro[2]);
        (macro[4], macro[6]) = (macro[6], macro[4]);
        for (int tower = 1; tower <= 6; tower++)
            if (macro[tower] == (int)role) return tower;
        return 0;
    }

    private Vector3? TowerSpot(PartyRole role)
    {
        int tower = SafeTower(role);
        return tower == 0 ? null : tower switch
        {
            1 => Tower(0),
            2 => Tower(4),
            3 => Tower(2),
            4 => Tower(5),
            5 => Tower(1),
            _ => Tower(3),
        };
    }

    private int SafeTower(PartyRole role)
    {
        if (state.BaitsHammer(role)) return 0;
        var chained = state.Chained.ToArray();
        var preferred = chained.Select(MacroTower).ToArray();
        var best = preferred;
        var bestScore = -1;
        foreach (var candidate in TowerOrders())
        {
            if (!CurseSafe(candidate) || !SideSafe(candidate)) continue;
            int score = 0;
            for (int i = 0; i < 6; i++)
                if (candidate[i] == preferred[i]) score++;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        int slot = Array.IndexOf(chained, role);
        return slot < 0 ? 0 : best[slot];
    }

    // Chain neighbours stack on opposite sides. Keep each side on its own towers so the leave path stays short.
    private static bool SideSafe(int[] towers)
    {
        for (int i = 0; i < 6; i++)
            if ((i % 2 == 0) != (towers[i] <= 3)) return false;
        return true;
    }

    private static bool CurseSafe(int[] towers)
    {
        for (int i = 0; i < 6; i++)
            if (Vector3.Distance(TowerOf(towers[i]), TowerOf(towers[(i + 1) % 6])) < 25f) return false;
        return towers.Distinct().Count() == 6;
    }

    private static Vector3 TowerOf(int macro) => macro switch
    {
        1 => Tower(0),
        2 => Tower(4),
        3 => Tower(2),
        4 => Tower(5),
        5 => Tower(1),
        _ => Tower(3),
    };

    private static IEnumerable<int[]> TowerOrders()
    {
        var order = new[] { 1, 2, 3, 4, 5, 6 };
        foreach (var perm in Permute(order, 0))
            yield return perm;
    }

    private static IEnumerable<int[]> Permute(int[] order, int start)
    {
        if (start == order.Length)
        {
            yield return (int[])order.Clone();
            yield break;
        }
        for (int i = start; i < order.Length; i++)
        {
            (order[start], order[i]) = (order[i], order[start]);
            foreach (var perm in Permute(order, start + 1))
                yield return perm;
            (order[start], order[i]) = (order[i], order[start]);
        }
    }

    // Powerful Light stacks while the curse is still up. Chain neighbours must stay on opposite sides.
    private bool NorthSide(PartyRole role) => state.NorthGroup(role);

    private bool HammerNorth(PartyRole role)
    {
        var baits = Enum.GetValues<PartyRole>().Where(state.BaitsHammer)
            .OrderBy(bait => HammerPriority[(int)bait]).ToArray();
        return baits.Length > 0 && baits[0] == role;
    }

    private bool WaitsOutside(PartyRole role) => state.Index(role) is 0 or 5;

    private static float HammerSnapshotAt(int wave) => HammerAt(wave) - FruHolyPuddles.SnapshotBeforeHit;

    private int Stacks(PartyRole role) => world.Party.Get(role)?.FindStatus(StatusId.Lightsteeped)?.Stacks ?? 0;

    private static Vector3 FromSim(float north, float east) => new(east * S, 0, -north * S);

    private static Vector3? Preposition(PartyRole role)
    {
        float angle = (RowColumn(role) - 1.5f) * MathF.PI / 4;
        return new(5 * MathF.Sin(angle), 0, (role.IsDps() ? 5 : -5) * MathF.Cos(angle));
    }

    private Vector3? HammerSpot(PartyRole role, int dropped)
    {
        float degrees = dropped == 4 ? 170f : 45f + dropped * 38f;
        float angle = degrees * MathF.PI / 180;
        var spot = new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle)) * (dropped == 4 ? 15.0f : 6.8f);
        return HammerNorth(role) ? spot : -spot;
    }

    private Vector3? GroupSpot(PartyRole role) => new Vector3(6.9f, 0, -17.2f) * (NorthSide(role) ? 1 : -1);

    private Vector3? LeaveTower(PartyRole role)
    {
        if (state.BaitsHammer(role)) return null;
        // Side waits only work from the matching CN tower. Go straight to the chain-parity stack.
        return state.BaitsHammer(role) ? null : GroupSpot(role);
    }

    private Vector3? OrbSafeSpot(PartyRole role, bool first)
    {
        var wideNorth = first == state.NorthOrbsFirst;
        return NorthSide(role)
            ? FromSim(wideNorth ? 37.2f : 42, wideNorth ? 27.8f : 16.7f)
            : FromSim(wideNorth ? -42 : -37.2f, wideNorth ? -16.7f : -27.8f);
    }

    private Vector3 MiddleWait(PartyRole role) => NorthSide(role)
        ? state.NorthOrbsFirst ? FromSim(16.1f, 0) : FromSim(7, 12)
        : state.NorthOrbsFirst ? FromSim(-7, -12) : FromSim(-16.1f, 0);

    // Second Banish III: MT/D3, ST/D2, H1/D1, H2/D4.
    private static PartyRole BanishPartner(PartyRole role) => role switch
    {
        PartyRole.MainTank => PartyRole.PhysRangedDps,
        PartyRole.OffTank => PartyRole.MeleeDpsB,
        PartyRole.RegenHealer => PartyRole.MeleeDpsA,
        PartyRole.ShieldHealer => PartyRole.CasterDps,
        PartyRole.MeleeDpsA => PartyRole.RegenHealer,
        PartyRole.MeleeDpsB => PartyRole.OffTank,
        PartyRole.PhysRangedDps => PartyRole.MainTank,
        _ => PartyRole.ShieldHealer,
    };

    private PartyRole BanishSeat(PartyRole role) => state.Pairs && role.IsDps() ? BanishPartner(role) : role;
    private Vector3? BanishSpot(PartyRole role) => ClockSpot(BanishSeat(role));

    // Lilydoll spread: D3 MT D4 / H1 H2 / D1 ST D2.
    private static Vector3? ClockSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => FromSim(18, 0),
        PartyRole.OffTank => FromSim(-18, 0),
        PartyRole.RegenHealer => FromSim(0, -18),
        PartyRole.ShieldHealer => FromSim(0, 18),
        PartyRole.MeleeDpsA => FromSim(-12, -12),
        PartyRole.MeleeDpsB => FromSim(-12, 12),
        PartyRole.PhysRangedDps => FromSim(12, -12),
        _ => FromSim(12, 12),
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
