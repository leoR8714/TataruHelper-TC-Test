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
            [state.LeapTarget] = d + 315f,
            [state.SpiralTargets[0]] = d + 135f,
            [state.SpiralTargets[1]] = d + 225f,
        };
        for (var i = 0; i < idle.Count; i++) spread[idle[i]] = d + 50f + i * 20f;
        ai.Move(When(TethersAt + 0.2f), () => ByRole(role => Bearing(spread[role], Edge)), casterArrivalTime: When(SkywardLeapAt - 1.5f));
        // Off the twisters, straight in.
        ai.Move(When(TwisterSnapshotAt + 0.05f), () => ByRole(role => Bearing(spread[role], Inner)), sprint: true);

        // TUUF: leap, both spirals and the green divebomb dodge clockwise. Green stands behind Charibert.
        // The other four spread along the east side, at least two tiles apart.
        var greenHasAltar = state.GreenTarget == state.AltarTarget;
        var spoke = new Dictionary<PartyRole, (float Bearing, float R)>
        {
            [state.LeapTarget] = (d + 315f + 40f, Edge),
            [state.SpiralTargets[0]] = (d + 135f + 40f, Edge),
            [state.SpiralTargets[1]] = (d + 225f + 40f, Edge),
            [state.GreenTarget] = (state.CharibertBearing, 18f),
        };
        var east = idle.Where(role => role != state.GreenTarget).ToArray();
        for (var i = 0; i < east.Length; i++)
            spoke[east[i]] = (d + 55f + i * 18f, 16f);
        ai.Move(When(TwistersActiveAt - 0.1f), () => ByRole(role => Bearing(spoke[role].Bearing, spoke[role].R)), arrivalTime: When(ProteansAt - 1.2f));

        // The green bait stays south until both dragons have locked their lanes.
        var pocket = PocketSpots(g);
        ai.Move(When(ProteansAt + 0.07f), () => ByRole(role => role == state.GreenTarget || role == state.LiquidTarget || role == state.AltarTarget ? null : pocket[role]));
        if (!greenHasAltar)
            ai.Move(When(CauterizeCastAt + 0.1f), () => ByRole(role => role == state.GreenTarget ? pocket[role] : null));
        // Dive-east is the Liquid Heaven side. Drops stay outside the pocket, then the player enters from that side.
        var liquidSide = state.DiveBearing + 90f;
        float[] liquidEast = [55f, 80f, 105f, 130f, 150f];
        for (var i = 0; i < liquidEast.Length; i++)
        {
            var next = Bearing(state.DiveBearing + liquidEast[i], 17f);
            ai.Move(When(LiquidHeavenAt[i] + 0.03f), () => ByRole(role => role == state.LiquidTarget ? next : null), jitter: 0.2f);
        }
        ai.Move(When(LiquidHeavenAt[^1] + 0.45f), () => ByRole(role => role == state.LiquidTarget ? SideEntry(g, liquidSide) : null));
        ai.Move(When(LiquidHeavenAt[^1] + 0.55f), () => ByRole(role => role == state.LiquidTarget ? pocket[role] : null));
        // Altar Pyre is baited on the dive-west side, then the target walks toward Grinnaux.
        var west = state.DiveBearing - 90f;
        float[] altarWest = [-40f, -10f, 20f, 50f];
        for (var i = 0; i < altarWest.Length; i++)
        {
            var at = greenHasAltar && i == 0 ? CauterizeCastAt + .1f : AltarFlareCastAt[i] + .03f;
            var next = Bearing(west + altarWest[i], 18f);
            ai.Move(When(at), () => ByRole(role => role == state.AltarTarget ? next : null), jitter: 0.2f);
        }
        ai.Move(When(AltarFlareCastAt[^1] + 0.03f), () => ByRole(role => role == state.AltarTarget ? pocket[role] : null));

        // Boss back, facing south: the main tank in front for the swings and Heavenly Heel, the off tank
        // beside it, everyone else behind him; as Heel lands the tanks swap in place (FFLogs: the off tank
        // takes the three Mights where the main tank stood, the boss never turns).
        ai.Move(When(ReappearAt + 0.6f), () => DragonsongP5Finale.Spots(swapped: false), casterArrivalTime: When(ReappearAt + 6f));
        foreach (var offset in new[] { 4.1f, 6.1f })
                ai.Move(When(HeavenlyHeelCastAt + offset), () => DragonsongP5Finale.Spots(DragonsongFight.Of(world)?.HeelMightHolder != PartyRole.MainTank), sprint: true);
    }

    private Vector3 SideEntry(float g, float east)
    {
        var pocket = Bearing(g, GrinnauxRadius);
        var from = Bearing(east, GrinnauxRadius + 4f);
        var delta = from - pocket;
        var length = delta.Length();
        return length < 0.1f ? pocket : pocket + delta * (4.5f / length);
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
