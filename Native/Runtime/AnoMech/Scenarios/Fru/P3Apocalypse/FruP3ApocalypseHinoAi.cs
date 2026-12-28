using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.Encounter;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P3Apocalypse.FruP3ApocalypseState;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

// Lilydoll 安置基準. TH stays on the D-1 side, DPS on the B-3 side.
// Duplicate water swaps the lower priority inside the group. The first safe pair picks the spread.
// Boss faces A / north. Idyll markers A-2 and C-4 are not used.
public sealed class FruP3ApocalypseHinoAi : IScenarioAi<FruP3ApocalypseState>
{
    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    private FruP3ApocalypseState state = null!;
    private SimWorld world = null!;
    private readonly bool[] tankHealerGroup = new bool[8];

    public void Run(FruP3ApocalypseState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        AssignGroups();
        var ai = new AiManager(world);
        world.Teaching.Explain(0, WaterAppliedAt, "啟示錄 · 安置基準", "坦奶組與輸出組分開。同組重複才換位，較前的人留下。", role =>
            $"{(TankHealer(role) ? "坦奶組" : "輸出組")}。坦奶看 D、1，輸出看 B、3。");
        world.Teaching.Explain(WaterAppliedAt, 12f, "啟示錄 · 黑暗之水", "同組同秒數或同無水，排序較後的人換組。", role =>
        {
            var water = state.WaterDuration(role) is > 0 and var duration ? $"第 {duration} 輪水" : "無水";
            return $"{water}。第一次分攤：坦奶組在 4 與 A 之間，輸出組在 2 與 C 之間。";
        });
        world.Teaching.Explain(24.85f, 11.2f, "啟示錄 · 第一次安置", "看第一個安全點，在本組負責的顏色側散開。不追光，也不去對側。", role =>
            $"你在{SafePairName(role)}散開，順序是內側左、內側右、外側左、外側右。");
        world.Teaching.Explain(36.05f, 14.75f, "啟示錄 · 暗夜舞踏技", "面向首領，坦奶組在左，輸出組在右。", role =>
            TankHealer(role) ? "面向首領站左側，擊退後四人分攤。" : "面向首領站右側，擊退後四人分攤。");

        ai.Move(0f, () => ByRole(role => Setup(role)));
        ai.Move(16.9f, () => ByRole(role => Setup(role)), arrivalTime: 20.2f);
        ai.Move(20.2f, () => ByRole(FirstStack), arrivalTime: WaterAt(1));
        ai.Move(22.85f, () => ByRole(role => Setup(role, spread: true)), arrivalTime: 24.8f);
        ai.Move(28f, () => ByRole(Spread), jitter: 0, precise: true, arrivalTime: WaveAt(0));
        ai.Move(WaveAt(1) + .05f, () => ByRole(role => ZRank(role) == 0 ? FruPositioning.Clock(SpreadSpoke(role), 4.2f) : Spread(role)),
            jitter: 0, precise: true);
        ai.Move(36.05f, () => ByRole(PostEruption), jitter: 0, precise: true);
        ai.Move(36.7f, () => ByRole(SecondStack), jitter: 0, precise: true, arrivalTime: WaveAt(3));
        ai.Move(WaterAt(2) + .05f, () => ByRole(role =>
            role == PartyRole.MainTank ? FruPositioning.Clock(BaitSpoke(role), 17.5f) : SecondStack(role)), jitter: 0, precise: true);
        ai.Move(45.15f, () => ByRole(KnockbackStack), jitter: 0f);
        ai.Move(48.4f, () => ByRole(ReturnStack), jitter: 0f);
    }

    private void AssignGroups()
    {
        for (var i = 0; i < 8; i++) tankHealerGroup[i] = i < 4;
        var supports = Leavers(0);
        var dps = Leavers(4);
        var count = Math.Min(supports.Length, dps.Length);
        for (var i = 0; i < count; i++)
        {
            tankHealerGroup[supports[i]] = false;
            tankHealerGroup[dps[i]] = true;
        }
    }

    // 同秒重複時，HTD 較後的人換組：H1、H2、MT、ST、D1 至 D4。
    private static int Htd(int seat) => seat switch { 2 => 0, 3 => 1, 0 => 2, 1 => 3, _ => seat };
    private int[] Leavers(int start) => Enumerable.Range(0, 4)
        .Where(duration => Enumerable.Range(start, 4).Count(i => state.WaterDurations[i] == duration) == 2)
        .Select(duration => Enumerable.Range(start, 4).Where(i => state.WaterDurations[i] == duration).OrderByDescending(Htd).First())
        .Order()
        .ToArray();

    private bool TankHealer(PartyRole role) => tankHealerGroup[(int)role];

    // First safe pair uses only the opening lights. Later waves stay on this group's markers.
    // TH: A1 or D4. DPS: B2 or C3. Never the opposite group's side, and never Idyll A-2 / C-4.
    // Waves 0 and 1 hit the opening spokes and the next pair. Stay on this group's untouched markers.
    private int[] SafeSpokes(PartyRole role)
    {
        var hit = new HashSet<int>();
        for (var step = 0; step <= 1; step++)
        {
            hit.Add(state.Spoke(step));
            hit.Add((state.Spoke(step) + 4) % 8);
        }
        var side = TankHealer(role) ? new[] { 0, 1, 6, 7 } : new[] { 2, 3, 4, 5 };
        var safe = side.Where(spoke => !hit.Contains(spoke)).ToArray();
        return safe.Length >= 2 ? safe[..2] : side;
    }

    // 内側左到外側右：D1 D2 MT ST D3 H1 D4 H2
    private static int ZPriority(PartyRole role) => role switch
    {
        PartyRole.MeleeDpsA => 0,
        PartyRole.MeleeDpsB => 1,
        PartyRole.MainTank => 2,
        PartyRole.OffTank => 3,
        PartyRole.PhysRangedDps => 4,
        PartyRole.RegenHealer => 5,
        PartyRole.CasterDps => 6,
        _ => 7,
    };

    private int ZRank(PartyRole role)
    {
        var members = Enum.GetValues<PartyRole>().Where(other => TankHealer(other) == TankHealer(role))
            .OrderBy(ZPriority).ToArray();
        return Array.IndexOf(members, role);
    }

    private Vector3 Setup(PartyRole role, bool spread = false)
    {
        var members = Enum.GetValues<PartyRole>().Where(other => TankHealer(other) == TankHealer(role)).OrderBy(other => other).ToArray();
        var index = Array.IndexOf(members, role);
        var anchor = TankHealer(role) ? Mid(Marker(7), Marker(0)) : Mid(Marker(3), Marker(4));
        if (!spread)
            return anchor + new Vector3(index % 2 == 0 ? -1.3f : 1.3f, 0, index < 2 ? -1.3f : 1.3f);
        var outward = Vector3.Normalize(anchor);
        var side = new Vector3(-outward.Z, 0, outward.X);
        var along = index < 2 ? -3.4f : 3.4f;
        var across = index % 2 == 0 ? -3.4f : 3.4f;
        var spot = Vector3.Normalize(anchor) * 9.5f + outward * along + side * across;
        return spot.Length() > 14f ? Vector3.Normalize(spot) * 14f : spot;
    }

    private Vector3 FirstStack(PartyRole role) => TankHealer(role)
        ? Mid(Marker(7), Marker(0))
        : Mid(Marker(3), Marker(4));

    private int SpreadSpoke(PartyRole role) => ZRank(role) == 0
        ? (CrowdSpoke(role) + (state.Clockwise ? 7 : 1)) % 8 : CrowdSpoke(role);

    private int BaitSpoke(PartyRole role) => (CrowdSpoke(role) + (state.Clockwise ? 7 : 1)) % 8;

    private Vector3 Spread(PartyRole role)
    {
        var rank = ZRank(role);
        var spoke = SpreadSpoke(role);
        if (rank < 2) return FruPositioning.Clock(spoke, 9.7f);
        return FruPositioning.Clock(spoke, 18.6f) + FruPositioning.Clock(spoke + 2, rank == 2 ? 3.4f : -3.4f);
    }

    private Vector3 PostEruption(PartyRole role)
        => ZRank(role) < 2 ? SecondStack(role) : FruPositioning.Clock(CrowdSpoke(role), 18.6f);

    private Vector3 SecondStack(PartyRole role)
        => FruPositioning.Clock(role == PartyRole.MainTank ? BaitSpoke(role) : CrowdSpoke(role), 4.2f);

    // Same inward stack spoke the passing crowd strat uses, keyed by the current group.
    private int CrowdSpoke(PartyRole role)
    {
        var spoke = state.Spoke(-1);
        return (spoke is 0 or >= 5) == TankHealer(role) ? spoke : (spoke + 4) % 8;
    }

    private Vector3 KnockbackStack(PartyRole role)
    {
        var boss = Oracle();
        var inward = boss.LengthSquared() > 0.01f ? Vector3.Normalize(-boss) : Vector3.UnitZ;
        var angle = (TankHealer(role) ? 30 : -30) * MathF.PI / 180;
        var direction = new Vector3(inward.X * MathF.Cos(angle) - inward.Z * MathF.Sin(angle), 0,
            inward.X * MathF.Sin(angle) + inward.Z * MathF.Cos(angle));
        return boss + direction * 2f;
    }

    private Vector3 ReturnStack(PartyRole role)
    {
        var boss = Oracle();
        var inward = boss.LengthSquared() > 0.01f ? Vector3.Normalize(-boss) : Vector3.UnitZ;
        var right = new Vector3(inward.Z, 0, -inward.X);
        return boss + inward * 2f + right * (TankHealer(role) ? -4f : 4f);
    }

    private Vector3 Oracle()
        => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP3)?.Position ?? Vector3.Zero;

    private static Vector3 Marker(int spoke) => FruPositioning.Clock(spoke, 10f);
    private static Vector3 Mid(Vector3 a, Vector3 b) => (a + b) * 0.5f;

    private string SafePairName(PartyRole role)
    {
        var spokes = SafeSpokes(role);
        return $"{MarkerName(spokes[0])}{MarkerName(spokes[1])}";
    }

    private static string MarkerName(int spoke) => spoke switch
    {
        0 => "A", 1 => "1", 2 => "B", 3 => "2", 4 => "C", 5 => "3", 6 => "D", _ => "4",
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role =>
        {
            var p = at(role);
            return (Vector2?)new Vector2(p.X, p.Z);
        }).ToArray()).NaturalOrder();
}
