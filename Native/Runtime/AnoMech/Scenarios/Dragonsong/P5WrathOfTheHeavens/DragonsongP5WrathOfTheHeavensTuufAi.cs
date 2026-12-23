using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Scenarios.Dragonsong.P5WrathOfTheHeavens.DragonsongP5WrathOfTheHeavensState;

namespace AnoMech.Scenarios.Dragonsong.P5WrathOfTheHeavens;

// CN party finder, 子言姐姐 BV1ML4y1w7S6 (frames P5 02m22s-08m41s), the dive side read as 12:
// - tethered players cross: the -30° knight's to 5:15, the +30° knight's to 6:45; the blue marker
//   to 10; the five others along the east edge, 2 to 4;
// - off the twisters inward, then everyone to one of eight 45° spokes for Ascalon's Mercy Revealed
//   (the green marker on Ser Charibert's side, 18y out, where the dragons' lanes cross);
// - TUUF: Liquid Heaven is baited on the dive-east side and enters Grinnaux's pocket from the side;
//   Altar Pyre is baited on the opposite side, then both move toward Grinnaux. Thunderstruck stand
//   outside the stack; everyone else stacks toward the center.
// Then the tanks: the main tank takes Heavenly Heel, the off tank the three Mights north of the boss.
// UNVERIFIED: the guide places the idle five 15° apart and doesn't spread the proteans; here they
// take 45° spokes so no one stands in two cones. The routes are this AI's, read off the frames.
public sealed class DragonsongP5WrathOfTheHeavensTuufAi : IScenarioAi<DragonsongP5WrathOfTheHeavensState>
{
    public string Name => "TUUF";
    public string Group => "TUUF";

    private const float Edge = 19f;
    private const float Inner = 14f;

    private DragonsongP5WrathOfTheHeavensState state = null!;

    public void Run(DragonsongP5WrathOfTheHeavensState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        float When(float at) => MathF.Max(0f, at - state.ClockSkip);
        bool Keep(float at) => at + 1e-4f >= state.ClockSkip;
        var d = state.DiveBearing;
        var g = state.GrinnauxBearing;
        var idle = Enum.GetValues<PartyRole>().Where(r => !state.Vulnerable(r)).ToList();

        // Stack south of the boss with the tank north, as the guide opens.
        if (Keep(0f)) ai.Move(When(0f), () => ByRole(role => role == PartyRole.MainTank ? Bearing(g, 4f) : Bearing(g + 180f, 5f)), casterArrivalTime: When(4f));

        // Spread for the charges, the leap and Twisting Dive.
        var spread = new Dictionary<PartyRole, float>
        {
            [state.LeapTarget] = d + 300f,
            [state.SpiralTargets[0]] = d + 157.5f,
            [state.SpiralTargets[1]] = d + 202.5f,
        };
        for (var i = 0; i < idle.Count; i++) spread[idle[i]] = d + 60f + i * 15f;
        ai.Move(When(TethersAt + 0.2f), () => ByRole(role => Bearing(spread[role], Edge)), casterArrivalTime: When(SkywardLeapAt - 1.5f));
        // Off the twisters, straight in.
        ai.Move(When(TwisterSnapshotAt + 0.05f), () => ByRole(role => Bearing(spread[role], Inner)), sprint: true);

        // TUUF: leap, both spirals and the green divebomb dodge clockwise. Green stands behind Charibert.
        // The other four spread along the east side, at least two tiles apart.
        var greenHasAltar = state.GreenTarget == state.AltarTarget;
        var spoke = new Dictionary<PartyRole, (float Bearing, float R)>();
        var taken = new List<float>();
        var snapshots = spread.Values.ToArray();
        void Seat(PartyRole role, float bearing, float radius)
        {
            spoke[role] = (bearing, radius);
            taken.Add(bearing);
        }
        float Norm(float degrees) => ((degrees % 360f) + 360f) % 360f;
        float Signed(float from, float to) => Norm(to - from + 180f) - 180f;
        bool Free(float bearing) => taken.All(other => MathF.Abs(Signed(other, bearing)) >= 32f);
        bool Clear(float bearing, float radius)
        {
            var at = Bearing(bearing, radius);
            return Free(bearing) && snapshots.All(snap => Vector3.Distance(at, Bearing(snap, Edge)) >= 2.8f) &&
                Vector3.Distance(at, Bearing(g, GrinnauxRadius)) >= 7f;
        }
        (float Bearing, float Radius) Place(float prefer, bool clockwise)
        {
            foreach (var radius in new[] { 18.5f, 16.5f, 14.5f, 12.5f })
            {
                for (var step = 0; step <= 90; step++)
                {
                    var delta = step * 2f;
                    if (Clear(prefer + delta, radius)) return (prefer + delta, radius);
                    if (!clockwise && step > 0 && Clear(prefer - delta, radius)) return (prefer - delta, radius);
                }
            }
            var best = prefer;
            var bestGap = -1f;
            for (var step = 0; step < 180; step++)
            {
                var bearing = prefer + step * 2f;
                var gap = taken.Count == 0 ? 180f : taken.Min(other => MathF.Abs(Signed(other, bearing)));
                if (gap > bestGap) { bestGap = gap; best = bearing; }
            }
            return (best, 16.5f);
        }
        var pocket = PocketSpots(g);
        var thunder = state.Thunderstruck.Select(role => pocket[role]).ToArray();
        bool Away(float bearing, float radius)
        {
            var at = Bearing(bearing, radius);
            return thunder.All(spot => Vector3.Distance(at, spot) >= 9.5f);
        }
        (float Bearing, float Radius) SeatSide(float prefer)
        {
            var placed = Place(prefer, false);
            return Away(placed.Bearing, placed.Radius) ? placed : Place(prefer, true);
        }
        float AngleOf(Vector3 point) => MathF.Atan2(point.X, -point.Z) * 180f / MathF.PI;
        float Nearer(float a, float b, float want) =>
            MathF.Abs(Signed(want, a)) <= MathF.Abs(Signed(want, b)) ? a : b;
        (float Bearing, float Radius) Beside(float side)
        {
            var point = Bearing(g, GrinnauxRadius) + Bearing(side, 13.5f);
            var radius = Math.Clamp(point.Length(), 16.2f, 18f);
            return (AngleOf(point), radius);
        }
        var eastSide = Nearer(g + 90f, g - 90f, d + 90f);
        var liquidEnd = Beside(eastSide);
        var altarEnd = Beside(eastSide + 180f);
        var liquidPrefer = d + 90f;
        var liquidToward = Signed(liquidPrefer, liquidEnd.Bearing);
        if (MathF.Abs(liquidToward) < 96f) liquidPrefer = liquidEnd.Bearing - MathF.CopySign(96f, liquidToward == 0f ? 1f : liquidToward);
        var liquidSeat = SeatSide(liquidPrefer);
        Seat(state.LiquidTarget, liquidSeat.Bearing, liquidSeat.Radius);
        if (!greenHasAltar)
        {
            var altarPrefer = d - 90f;
            var towardEnd = Signed(altarPrefer, altarEnd.Bearing);
            if (MathF.Abs(towardEnd) < 84f) altarPrefer = altarEnd.Bearing - MathF.CopySign(84f, towardEnd == 0f ? 1f : towardEnd);
            var altarSeat = SeatSide(altarPrefer);
            Seat(state.AltarTarget, altarSeat.Bearing, altarSeat.Radius);
        }
        var green = Place(state.CharibertBearing, false);
        Seat(state.GreenTarget, green.Bearing, green.Radius);
        if (!spoke.ContainsKey(state.LeapTarget))
        {
            var leap = Place(spread[state.LeapTarget] + 28f, true);
            Seat(state.LeapTarget, leap.Bearing, leap.Radius);
        }
        foreach (var role in state.SpiralTargets.Where(role => !spoke.ContainsKey(role)))
        {
            var dodge = Place(spread[role] + 22f, true);
            Seat(role, dodge.Bearing, dodge.Radius);
        }
        var east = idle.Where(role => !spoke.ContainsKey(role)).ToArray();
        float[] eastSlots = [d + 42f, d + 78f, d + 114f, d + 150f];
        for (var i = 0; i < east.Length; i++)
        {
            var slot = Place(eastSlots[Math.Min(i, eastSlots.Length - 1)], false);
            Seat(east[i], slot.Bearing, slot.Radius);
        }
        float[] RimBearings(float start, float end, int drops, float travel)
        {
            var delta = Signed(start, end);
            delta = Math.Clamp(delta, -travel * (drops - 1), travel * (drops - 1));
            var bearings = new float[drops];
            bearings[0] = start;
            for (var i = 1; i < drops; i++) bearings[i] = start + delta * i / (drops - 1);
            return bearings;
        }
        var liquidBearings = RimBearings(spoke[state.LiquidTarget].Bearing, liquidEnd.Bearing, LiquidHeavenAt.Length, 26f);
        var liquidRadius = spoke[state.LiquidTarget].R;
        var altarTravel = greenHasAltar ? 36f : 30f;
        var altarDelta = Signed(spoke[state.AltarTarget].Bearing, altarEnd.Bearing);
        altarDelta = Math.Clamp(altarDelta, -altarTravel * (AltarFlareCastAt.Length - 1), altarTravel * (AltarFlareCastAt.Length - 1));
        var altarBearings = new float[AltarFlareCastAt.Length];
        altarBearings[0] = spoke[state.AltarTarget].Bearing;
        for (var i = 1; i < altarBearings.Length; i++)
            altarBearings[i] = altarBearings[0] + altarDelta * i / (altarBearings.Length - 1);
        var altarRadius = spoke[state.AltarTarget].R;
        ai.Move(When(TwistersActiveAt - 0.1f), () => ByRole(role => Bearing(spoke[role].Bearing, Inner)),
            sprint: true, jitter: 0, precise: true);
        ai.Move(When(TwistersActiveAt + 1.3f), () => ByRole(role => Bearing(spoke[role].Bearing, spoke[role].R)),
            arrivalTime: When(ProteansAt - 1.2f), jitter: 0, precise: true);

        // The green bait stays south until both dragons have locked their lanes.
        ai.Move(When(ProteansAt + 0.07f), () => ByRole(role => role == state.GreenTarget || role == state.LiquidTarget || role == state.AltarTarget ? null : pocket[role]));
        if (!greenHasAltar)
            ai.Move(When(CauterizeCastAt + 0.1f), () => ByRole(role => role == state.GreenTarget ? pocket[role] : null));
        for (var i = 0; i < liquidBearings.Length - 1; i++)
        {
            var depart = LiquidHeavenAt[i] + .03f;
            var arrive = LiquidHeavenAt[i + 1] - .08f;
            var from = liquidBearings[i];
            var to = liquidBearings[i + 1];
            var hops = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(to - from) / 16f));
            for (var hop = 1; hop <= hops; hop++)
            {
                var at = depart + (arrive - depart) * (hop - 1) / hops;
                var next = Bearing(from + (to - from) * hop / hops, liquidRadius);
                ai.Move(When(at), () => ByRole(role => role == state.LiquidTarget ? next : null), sprint: true, jitter: 0, precise: true);
            }
        }
        ai.Move(When(LiquidHeavenAt[^1] + 0.03f), () => ByRole(role => role == state.LiquidTarget ? pocket[role] : null), sprint: true, jitter: 0, precise: true);
        for (var i = 0; i < altarBearings.Length - 1; i++)
        {
            var depart = greenHasAltar && i == 0 ? CauterizeCastAt + .1f : AltarFlareCastAt[i] + .03f;
            var arrive = AltarFlareCastAt[i + 1] - .12f;
            var from = altarBearings[i];
            var to = altarBearings[i + 1];
            var hops = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(to - from) / 18f));
            for (var hop = 1; hop <= hops; hop++)
            {
                var at = depart + (arrive - depart) * (hop - 1) / hops;
                var next = Bearing(from + (to - from) * hop / hops, altarRadius);
                ai.Move(When(at), () => ByRole(role => role == state.AltarTarget ? next : null), sprint: true, jitter: 0, precise: true);
            }
        }
        ai.Move(When(AltarFlareCastAt[^1] + 0.03f), () => ByRole(role => role == state.AltarTarget ? pocket[role] : null), sprint: true, jitter: 0, precise: true);

        // Boss back, facing south: the main tank in front for the swings and Heavenly Heel, the off tank
        // beside it, everyone else behind him; as Heel lands the tanks swap in place (FFLogs: the off tank
        // takes the three Mights where the main tank stood, the boss never turns).
        ai.Move(When(ReappearAt + 0.6f), () => DragonsongP5Finale.Spots(swapped: false), casterArrivalTime: When(ReappearAt + 6f));
        foreach (var offset in new[] { 4.1f, 6.1f })
                ai.Move(When(HeavenlyHeelCastAt + offset), () => DragonsongP5Finale.Spots(DragonsongFight.Of(world)?.HeelMightHolder != PartyRole.MainTank), sprint: true);
    }

    // In Ser Grinnaux's frame (him 9y north): the Thunderstruck two stand outside the stack, 8y apart,
    // and the rest stand toward the center. Liquid Heaven enters from the dive-east side.
    private Dictionary<PartyRole, Vector3> PocketSpots(float g)
    {
        Vector3 Rot(Vector3 p) => Bearing(g + MathF.Atan2(p.X, -p.Z) * 180f / MathF.PI, p.Length());
        int Side(PartyRole r) => r == state.AltarTarget ? 0 : r == state.LiquidTarget ? 2 : 1;
        var spots = new Dictionary<PartyRole, Vector3>();
        var thunder = state.Thunderstruck.OrderBy(Side).ThenBy(r => r).ToList();
        spots[thunder[0]] = Rot(new Vector3(-4f, 0, -12f));
        spots[thunder[1]] = Rot(new Vector3(4f, 0, -12f));
        var west = new List<Vector3> { new(-2, 0, -5.5f), new(-1, 0, -4) };
        var east = new List<Vector3> { new(2, 0, -5.5f), new(1, 0, -4) };
        var middle = new List<Vector3> { new(0, 0, -5), new(0, 0, -6.5f) };
        Vector3 Take(List<Vector3> first)
        {
            var from = first.Count > 0 ? first : middle.Count > 0 ? middle : west.Count > 0 ? west : east;
            var p = from[0];
            from.RemoveAt(0);
            return p;
        }
        foreach (var role in Enum.GetValues<PartyRole>().Where(r => !spots.ContainsKey(r)).OrderBy(r => Side(r) == 1))
            spots[role] = Rot(Take(Side(role) switch { 0 => west, 2 => east, _ => middle }));
        return spots;
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
