using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Combat.ActionCombat;

// AoeQuery lives in Core/Game/CharacterFind.cs and has no DistanceToShape on this fork.
internal static class ActionGeometry
{
    internal static float? DistanceToShape(CastType castType, Placement pose, float range, float? size, float halfWidth, Vector3 point)
    {
        var rotation = pose.Rotation;
        var dx = point.X - pose.Position.X;
        var dz = point.Z - pose.Position.Z;
        var fwd = dx * MathF.Sin(rotation) + dz * MathF.Cos(rotation);
        var side = dx * MathF.Cos(rotation) - dz * MathF.Sin(rotation);
        var dist = MathF.Sqrt(dx * dx + dz * dz);
        return castType switch
        {
            CastType.Circle or CastType.Circle2 or CastType.GroundCircle or CastType.Custom => dist - range,
            CastType.Cone2 or CastType.Cone => ConeDistance(fwd, side, dist, size ?? MathF.PI / 6f, range),
            CastType.Charge => BoxDistance(fwd - (size ?? 100f) / 2f, side, (size ?? 100f) / 2f, halfWidth),
            CastType.Rectangle2 or CastType.Rectangle => BoxDistance(fwd - range / 2f, side, range / 2f, halfWidth),
            CastType.Donut => MathF.Max(dist - range, (size ?? 0f) - dist),
            CastType.Cross => MathF.Min(BoxDistance(fwd, side, range, halfWidth), BoxDistance(fwd, side, halfWidth, range)),
            _ => null,
        };
    }

    private static float BoxDistance(float alongX, float alongY, float halfX, float halfY)
    {
        var qx = MathF.Abs(alongX) - halfX;
        var qy = MathF.Abs(alongY) - halfY;
        var outside = MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f));
        return outside + MathF.Min(MathF.Max(qx, qy), 0f);
    }

    private static float ConeDistance(float fwd, float side, float dist, float halfAngle, float range)
    {
        var angle = MathF.Atan2(MathF.Abs(side), fwd);
        var toEdgeRay = angle - halfAngle >= MathF.PI / 2f ? dist : dist * MathF.Sin(angle - halfAngle);
        return MathF.Max(dist - range, toEdgeRay);
    }
}
