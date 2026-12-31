using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dragonsong.P2SanctityMeteors;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using static AnoMech.Scenarios.Dragonsong.P2SanctityOfTheWard.DragonsongP2SanctityOfTheWardState;

using AnoMech.Scenarios.Dragonsong;

namespace AnoMech.Scenarios.Dragonsong.P2SanctityOfTheWard;

public sealed class DragonsongP2SanctityOfTheWardTuufAi : IDragonsongSanctityAi
{
    public string Name => "TUUF";
    public string Group => "TUUF";

    private const float RimSpot = 20f;

    private DragonsongP2SanctityOfTheWardState state = null!;

    public void Run(DragonsongP2SanctityOfTheWardState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        var east = state.EastGroup();
        var firstOffset = state.ChargesEarly ? 15f : 11.7f;
        var moveOn = state.ChargesEarly ? SphereAt(2) + 0.1f : SphereAt(4) + 0.1f;
        var turnAt = world.Events.Elapsed + moveOn;
        bool NearKnight(PartyRole role) => east[role] == (state.ZephirinBearing < 180);
        bool ChangedGroup(PartyRole role) => east[role] != (GroupTwo(role) == (state.ZephirinBearing < 180));
        world.Teaching.Explain(9.5f, 14f, "聖杖 · 分組與凝視", "一刀遠離澤菲蘭，二刀靠近澤菲蘭。同組雙點名時，對應職責與另一組互換。",
            role => (role == state.FirstSever ? "一刀，" : role == state.SecondSever ? "二刀，" :
                    ChangedGroup(role) ? "跨組補位，" : "留在本組，") +
                (NearKnight(role) ? "靠近澤菲蘭。" : "遠離澤菲蘭。") +
                (state.Clockwise ? "順時針" : "逆時針") + "繞球，背對雙眼。",
            role => Bearing(state.SafeBearing(east[role], world.Events.Elapsed < turnAt ? firstOffset : 33.3f), RimSpot));

        ai.Move(0f, () => ByRole(role => new Vector3(GroupTwo(role) ? 3 : -3, 0, .5f + (int)role / 2)), jitter: 0);
        ai.Move(9.5f, () => ByRole(role => Bearing(state.SafeBearing(east[role], firstOffset), RimSpot)), casterArrivalTime: SeverAt(0) - 1.5f);
        world.Events.Add(17.1f, () => FaceAwayFromGazes(world));
        ai.Move(moveOn, () => ByRole(role => Bearing(state.SafeBearing(east[role], 33.3f), RimSpot)), jitter: 0.2f);
        ai.Move(SphereAt(SpheresPerKnight - 1) + .05f, () => ByRole(role => DragonsongP2SanctityMeteorsTuufAi.HomeSpot(role)), jitter: 0, precise: true);
    }

    // Group 2 is ST H2 D2 D4 and stands beside Zephirin. Group 1 is opposite.
    private static bool GroupTwo(PartyRole role) => role is PartyRole.OffTank or PartyRole.ShieldHealer or PartyRole.MeleeDpsB or PartyRole.CasterDps;

    private static PartyRole Partner(PartyRole role) => role switch
    {
        PartyRole.MainTank => PartyRole.OffTank,
        PartyRole.OffTank => PartyRole.MainTank,
        PartyRole.RegenHealer => PartyRole.ShieldHealer,
        PartyRole.ShieldHealer => PartyRole.RegenHealer,
        PartyRole.MeleeDpsA => PartyRole.MeleeDpsB,
        PartyRole.MeleeDpsB => PartyRole.MeleeDpsA,
        PartyRole.PhysRangedDps => PartyRole.CasterDps,
        _ => PartyRole.PhysRangedDps,
    };

    internal static IReadOnlyDictionary<PartyRole, bool> SeverSides(PartyRole first, PartyRole second, bool knightEast)
    {
        var east = Enum.GetValues<PartyRole>().ToDictionary(role => role, role => GroupTwo(role) == knightEast);
        east[first] = !knightEast;
        east[second] = knightEast;
        if (GroupTwo(first) == GroupTwo(second))
        {
            var swap = GroupTwo(first) ? Partner(first) : Partner(second);
            east[swap] = GroupTwo(first) == knightEast;
        }
        return east;
    }

    // The facing that keeps both the eye and Thordan furthest out of the front 90°.
    public void FaceAwayFromGazes(SimWorld world, bool refreshManaged = false)
    {
        var eye = Bearing(state.EyeBearing, 40f);
        var king = Bearing(state.ThordanBearing, ThordanRimRadius);
        foreach (var member in world.Party.ActiveMembers().Where(m => m.IsAlive()))
        {
            if (refreshManaged && !DragonsongHelpers.CanRefreshFacing(member)) continue;
            var p = DragonsongHelpers.Flat(member.Position);
            var best = Enumerable.Range(0, 72).Select(i => i * MathF.PI / 36f)
                .OrderByDescending(r => MathF.Min(Off(r, king - p), Off(r, eye - p))).First();
            member.TurnTo(best);
        }
    }

    // Angle between facing `rotation` and the direction `toward`.
    private static float Off(float rotation, Vector3 toward)
    {
        var facing = new Vector2(MathF.Sin(rotation), MathF.Cos(rotation));
        var to = Vector2.Normalize(new Vector2(toward.X, toward.Z));
        return MathF.Acos(Math.Clamp(Vector2.Dot(facing, to), -1f, 1f));
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
