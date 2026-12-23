using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Scenarios.Dragonsong.P2StrengthOfTheWard.DragonsongP2StrengthOfTheWardState;

namespace AnoMech.Scenarios.Dragonsong.P2StrengthOfTheWard;

public sealed class DragonsongP2StrengthOfTheWardTuufAi : IScenarioAi<DragonsongP2StrengthOfTheWardState>
{
    public string Name => "TUUF";
    public string Group => "TUUF";

    private static readonly PartyRole[] MtGroup = [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps];
    private static readonly PartyRole[] StGroup = [PartyRole.OffTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.CasterDps];
    private static readonly string[] LeapHints = ["藍點去左側，跳躍後進左塔。", "藍點去後方，跳躍後進正下塔。", "藍點去右側，跳躍後進右塔。"];
    private static readonly float[] LeapOffsets = [-100f, 180f, 100f];
    private static readonly string[] StackHints = ["在托爾丹腳下靠左分攤，隨後進左上塔。", "在托爾丹腳下居中分攤，隨後進正上塔。", "在托爾丹腳下靠右分攤，隨後進右上塔。"];

    private DragonsongP2StrengthOfTheWardState state = null!;
    private PartyRole[] leapOrder = [];
    private PartyRole[] stackOrder = [];
    private const float StackSpacing = 1.1f;
    private const float ObserveLeapAt = ThordanEdgeAt + .02f;
    private const float LeapSpreadAt = 42.8f;

    public void Run(DragonsongP2StrengthOfTheWardState stateParam, SimWorld world)
    {
        state = stateParam;
        leapOrder = [];
        stackOrder = Enum.GetValues<PartyRole>().Where(r => !r.IsTank() && !state.Leapers.Contains(r)).ToArray();
        var ai = new AiManager(world);
        float When(float at) => MathF.Max(0f, at - state.ClockSkip);
        bool Keep(float at) => at + 1e-4f >= state.ClockSkip;
        var spreadAt = world.Events.Elapsed + When(LeapSpreadAt);
        var mercyLockedAt = world.Events.Elapsed + When(MercyConesAt);
        var secondHalfTowerAt = world.Events.Elapsed + When(DragonsRageAt + .07f);
        var takeLinesUntil = world.Events.Elapsed + When(BashTethersAt + .75f);
        world.Teaching.Explain(When(KnightsLandAt), SpiralThrustAt - KnightsLandAt, "雷槍 · 百雷", "北（西）半場 H1、D1、MT、D3，南（東）半場 H2、D2、ST、D4。",
            role => "在安全區面向場中，" + (GroupOf(role).Index switch
            {
                0 => "坦克貼外側居中。", 1 => "治療站內側居中。",
                2 => "D1、D2 站左側。", _ => "D3、D4 站右側。"
            }), GapSpot);
        world.Teaching.Explain(When(35f), 4.4f, "大地震 · 阿斯卡隆之仁·隱秘", "穿進內圈集合誘導扇形，讀條結束立刻橫向穿出。",
            _ => world.Events.Elapsed < mercyLockedAt ? "隨大地震穿進安全點內圈集合，集中誘導隱秘扇形。" : "隱秘扇形方向已鎖定，立刻橫向走出扇形。",
            role => world.Events.Elapsed < mercyLockedAt ? MercyBaitSpot(role) : MercyDodgeSpot(role));
        world.Teaching.Explain(When(ObserveLeapAt), TowersAt - ObserveLeapAt, "蒼穹騎士團 · 跳躍與衝鋒", "以托爾丹為正北，雙坦各接一條衝鋒線。",
            role => role.IsTank() ? role == PartyRole.MainTank ? "截左騎士的線，帶到人群右側貼邊分攤。" : "截右騎士的線，帶到人群左側貼邊分攤。" :
                !state.Leapers.Contains(role) ? StackHints[StackIndex(role)] :
                world.Events.Elapsed < spreadAt || leapOrder.Length == 0 ? "藍標先往下走，左、下、右各站一人，先到先得。" : LeapHints[LeaperIndex(role)],
            role => world.Events.Elapsed >= secondHalfTowerAt ? TowerSpot(role)
                : world.Events.Elapsed < spreadAt && state.Leapers.Contains(role) ? LeapApproach(role)
                : world.Events.Elapsed < takeLinesUntil ? InterceptSpot(role) : SecondHalfSpot(role));

        if (Keep(0f)) ai.Move(When(0f), () => ByRole(OpeningMercyBaitSpot), arrivalTime: 2.8f);
        if (Keep(3.1f)) ai.Move(When(3.1f), () => ByRole(OpeningMercyDodgeSpot), jitter: 0.2f, arrivalTime: 4.4f);
        if (Keep(4.7f)) ai.Move(When(4.7f), () => ByRole(role => role == PartyRole.MainTank ? OpeningMercyBaitSpot(role) :
            DragonsongFight.Of(world) is { SourceOwnsActions: true } && world.Party.Get(role) is { } actor &&
            MeleeApproach.CloseRange(actor) ? OpeningMercyBaitSpot(role) : null), arrivalTime: 6.0f);

        ai.Move(When(KnightsLandAt), () => ByRole(GapSpot), jitter: 0, sprint: true, precise: true, casterArrivalTime: When(SpiralThrustAt - .6f));
        ai.Move(When(SpiralThrustAt + .25f), () => ByRole(OuterMercyBaitWaitingSpot), jitter: 0, precise: true);
        ai.Move(When(35.0f), () => ByRole(HealerMercyBaitSpot), jitter: 0, precise: true);
        ai.Move(When(36.85f), () => ByRole(MercyBaitSpot), jitter: 0, precise: true);
        ai.Move(When(MercyConesAt + .05f), () => ByRole(MercyDodgeSpot), jitter: 0, precise: true);

        ScheduleLeapPositions(world, ai);
        ScheduleStackLine(world, ai);
        world.Events.Add(When(BashTethersAt + .05f), () =>
        {
            foreach (var beam in world.Children.OfType<SimTether>().Where(t =>
                t.IsActive && t.TetherId == TetherId.HolyShieldBash && t.A is SimEnemy))
            {
                var knight = ((SimEnemy)beam.A!).BNpcBaseId;
                if (knight is not (BNpcBaseId.SerJanlenoux or BNpcBaseId.SerAdelphel)) continue;
                var role = knight == BNpcBaseId.SerJanlenoux ? PartyRole.MainTank : PartyRole.OffTank;
                if (world.Party.Get(role) is { } tank && tank.IsAlive() && world.Party.IsBotDriven(tank) && beam.B != tank)
                    tank.Intercept(beam);
            }
        });
        ai.Move(When(BashTethersAt + .75f), () => ByRole(role => role.IsTank() ? SecondHalfSpot(role) : null),
            jitter: 0, sprint: true, precise: true);
        ai.Move(When(DragonsRageAt + .07f), () => ByRole(TowerSpot), jitter: 0, precise: true);

        static Vector3 TankSpot(PartyRole role) => role == PartyRole.MainTank ? new(0, 0, -3) : new(-4, 0, -1);
        if (DragonsongFight.Of(world) is { SourceOwnsActions: true, SourceOwnsP1Support: true })
        {
            ai.Move(When(TowersAt + .2f), () => ByRole(role => role.IsTank() ? null : Behind(role)), casterArrivalTime: When(61f));
            world.Events.Add(When(BashAt), () => ai.Move(DragonsongP2StrengthOfTheWardScenario.LastBladedanceHitAfterBash + .15f,
                () => ByRole(role => role.IsTank() ? TankSpot(role) : null), sprint: true));
        }
        else
            ai.Move(When(55f), () => ByRole(role => role.IsTank() ? TankSpot(role) : Behind(role)), casterArrivalTime: When(61f));
        foreach (var at in new[] { 71.4f, 73.3f })
            ai.Move(When(at), () => ByRole(role => role.IsTank() ? role == (DragonsongFight.Of(world)?.HeelMightHolder ?? PartyRole.OffTank)
                ? new Vector3(0, 0, -3) : new Vector3(4, 0, -1) : null), arrivalTime: When(74.0f));
    }

    internal static Vector3 OpeningSpot(PartyRole role, PartyRole holder)
        => new(0, 0, role == holder ? -3 : 3);

    private static Vector3? OpeningMercyBaitSpot(PartyRole role) => OpeningSpot(role, PartyRole.MainTank);

    private static Vector3? OpeningMercyDodgeSpot(PartyRole role)
        => role == PartyRole.MainTank ? new Vector3(5, 0, -3) : new Vector3((int)role % 2 == 0 ? -6 : 6, 0, 4);

    private static (bool Mt, int Index) GroupOf(PartyRole role)
        => Array.IndexOf(MtGroup, role) is var i and >= 0 ? (true, i) : (false, Array.IndexOf(StGroup, role));

    // MT group takes West through North-East. ST group takes South-West through East.
    private float GapBearing(PartyRole role)
    {
        var gap = state.SafeGap * 45f;
        var mt = gap is >= 270f or <= 45f ? gap : gap + 180f;
        return GroupOf(role).Mt ? mt : mt + 180f;
    }

    private Vector3? GapSpot(PartyRole role)
    {
        var g = GapBearing(role);
        return GroupOf(role).Index switch
        {
            0 => Bearing(g, 19.5f),
            1 => Bearing(g, 13f),
            2 => Bearing(g + 17f, 19.5f),
            _ => Bearing(g - 17f, 19.5f),
        };
    }

    private Vector3? OuterMercyBaitWaitingSpot(PartyRole role)
        => GroupOf(role).Index != 1 ? Bearing(GapBearing(role), 18.6f) : null;

    private Vector3? HealerMercyBaitSpot(PartyRole role)
        => GroupOf(role).Index == 1 ? MercyBaitSpot(role) : null;

    private Vector3? MercyBaitSpot(PartyRole role)
        => Bearing(GapBearing(role), 10.5f);

    private Vector3? MercyDodgeSpot(PartyRole role)
        => Bearing(GapBearing(role) + (GroupOf(role).Index % 2 == 0 ? -26f : 26f), 9.5f);

    private void ScheduleLeapPositions(SimWorld world, AiManager ai)
    {
        var claimed = new HashSet<PartyRole>();
        PartyRole[] LeftToRight() => state.Leapers
            .OrderBy(role => Vector3.Dot(world.Party.Get(role)?.Position ?? Vector3.Zero, Bearing(state.ThordanBearing + 90f, 1)))
            .ThenBy(role => role).ToArray();
        float When(float at) => MathF.Max(0f, at - state.ClockSkip);
        world.Events.Add(When(ObserveLeapAt), () => leapOrder = LeftToRight());
        ai.Move(When(ThordanEdgeAt + .05f), () => ByRole(role =>
            state.Leapers.Contains(role) ? LeapApproach(role) : InterceptSpot(role)), jitter: 0, sprint: true, precise: true);

        for (var at = ThordanEdgeAt + .2f; at < BashTethersAt; at += .15f)
        {
            var redirect = at >= LeapSpreadAt;
            world.Events.Add(When(at), () =>
            {
                if (claimed.Count == 3 || leapOrder.Length != 3) return;
                var changed = false;
                for (var lane = 0; lane < 3; lane++)
                {
                    if (claimed.Contains(leapOrder[lane])) continue;
                    var spot = LeapSpot(lane);
                    var first = state.Leapers.Where(role => !claimed.Contains(role) && world.Party.Get(role) is { } actor &&
                            actor.IsAlive() && Vector3.DistanceSquared(actor.Position, spot) < 9f * 9f)
                        .OrderBy(role => Vector3.DistanceSquared(world.Party.Get(role)!.Position, spot)).Select(role => (PartyRole?)role).FirstOrDefault();
                    if (first is not { } owner) continue;
                    var oldLane = LeaperIndex(owner);
                    changed |= oldLane != lane;
                    (leapOrder[lane], leapOrder[oldLane]) = (owner, leapOrder[lane]);
                    claimed.Add(owner);
                }
                if (!changed) return;
                var free = new Queue<PartyRole>(LeftToRight().Where(r => !claimed.Contains(r)));
                for (var i = 0; i < leapOrder.Length; i++)
                    if (!claimed.Contains(leapOrder[i])) leapOrder[i] = free.Dequeue();
                if (redirect) ai.Move(0, () => ByRole(role => state.Leapers.Contains(role) ? SecondHalfSpot(role) : null),
                    jitter: 0, sprint: true, precise: true);
            });
        }
        ai.Move(When(LeapSpreadAt), () => ByRole(role => state.Leapers.Contains(role) ? SecondHalfSpot(role) : null),
            jitter: 0, sprint: true, precise: true);
    }

    private Vector3? LeapApproach(PartyRole role) => leapOrder.Length == 0 ? null :
        Bearing(state.ThordanBearing + 180f, 5f) + Bearing(state.ThordanBearing + 90f, (LeaperIndex(role) - 1) * 5f);

    private Vector3 LeapSpot(int lane) => Bearing(state.ThordanBearing + LeapOffsets[lane], 19.5f);

    private void ScheduleStackLine(SimWorld world, AiManager ai)
    {
        var defaults = stackOrder;
        var north = Bearing(state.ThordanBearing, 1);
        var right = Bearing(state.ThordanBearing + 90f, 1);
        var lineup = new Dictionary<PartyRole, float>();
        void Observe()
        {
            var changed = false;
            foreach (var role in defaults)
            {
                if (world.Party.Get(role) is not { } actor || !actor.IsAlive() || world.Party.IsBotDriven(actor)) continue;
                var lateral = Vector3.Dot(actor.Position, right);
                if (Vector3.Dot(actor.Position, north) < 17.5f || MathF.Abs(lateral) > 4f) continue;
                // The group closes ranks for Rage. Keep the side shown before everyone stacked.
                if (lineup.TryGetValue(role, out var previous) &&
                    (MathF.Abs(lateral) < StackSpacing / 2 || MathF.Abs(lateral - previous) < .1f)) continue;
                lineup[role] = lateral;
                changed = true;
            }
            if (!changed) return;
            var free = new List<int> { 0, 1, 2 };
            var next = new PartyRole[3];
            foreach (var (role, offset) in lineup.OrderByDescending(p => MathF.Abs(p.Value)))
            {
                var lane = free.MinBy(i => MathF.Abs((i - 1) * StackSpacing - offset));
                next[lane] = role;
                free.Remove(lane);
            }
            var remaining = defaults.Where(r => !lineup.ContainsKey(r)).ToArray();
            for (var i = 0; i < free.Count; i++) next[free[i]] = remaining[i];
            if (next.SequenceEqual(stackOrder)) return;
            stackOrder = next;
            ai.Move(0, () => ByRole(role => stackOrder.Contains(role) ? SecondHalfSpot(role) : null),
                jitter: 0, precise: true);
        }
        for (var at = BashTethersAt + .8f; at < LeapAt - 1f; at += .15f)
            world.Events.Add(MathF.Max(0f, at - state.ClockSkip), Observe);
    }

    private Vector3? InterceptSpot(PartyRole role)
        => role.IsTank() ? Vector3.Lerp(state.KnightSpot(role == PartyRole.MainTank), Bearing(state.ThordanBearing, 19f), .25f)
            : SecondHalfSpot(role);

    private Vector3? SecondHalfSpot(PartyRole role)
    {
        if (leapOrder.Length == 0) return null;
        var t = state.ThordanBearing;
        if (role == PartyRole.MainTank) return Bearing(t + 18f, 20.5f);
        if (role == PartyRole.OffTank) return Bearing(t - 18f, 20.5f);
        var leap = LeaperIndex(role);
        // Fan toward the three northern towers while still inside every possible
        // Rage circle and outside the two 8y-wide crossing charges.
        return leap >= 0 ? LeapSpot(leap)
            : Bearing(t, 19.25f) + Bearing(t + 90f, (StackIndex(role) - 1) * StackSpacing);
    }

    private Vector3? TowerSpot(PartyRole role)
    {
        if (role.IsTank() || leapOrder.Length == 0) return null;
        var t = state.ThordanBearing;
        var leap = LeaperIndex(role);
        if (leap >= 0) return Bearing(t + new[] { 270f, 180f, 90f }[leap], DragonsongP2StrengthOfTheWardScenario.TowerRadius);
        return Bearing(t + new[] { 315f, 0f, 45f }[StackIndex(role)], DragonsongP2StrengthOfTheWardScenario.TowerRadius);
    }

    private int LeaperIndex(PartyRole role) => Array.IndexOf(leapOrder, role);
    private int StackIndex(PartyRole role) => Array.IndexOf(stackOrder, role);

    private static Vector3 Behind(PartyRole role) => new((int)role % 2 == 0 ? -2 : 2, 0, 4);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();

    private static IAiMove Single(PartyRole role, Vector3 at) => AiMove.Single(role, new Vector2(at.X, at.Z));
}
