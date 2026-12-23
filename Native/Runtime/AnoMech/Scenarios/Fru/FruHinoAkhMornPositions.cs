using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru;

internal static class FruHinoAkhMornPositions
{
    internal const float StackShareRadius = 4f;
    internal const float MemberHitboxMargin = 1f;
    internal const float SoloOffsetZ = StackShareRadius + MemberHitboxMargin + 6f;
    internal static readonly Vector3 CenterStack = Vector3.Zero;
    // A is north, beside the memory crystal. Solo tanks stand on B / D.
    internal static Vector3 SoloMainTank => new(SoloOffsetZ, 0, 0);
    internal static Vector3 SoloOffTank => new(-SoloOffsetZ, 0, 0);
    internal static Vector3 DarklitAkhMorn(PartyRole role) => role == PartyRole.MainTank ? SoloMainTank : CenterStack;
    internal static Vector3 CrystallizeAkhMorn(PartyRole role) => role == PartyRole.OffTank ? SoloOffTank : CenterStack;
}
