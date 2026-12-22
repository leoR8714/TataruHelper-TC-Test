using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

public sealed class FruHinoAkhMornTests
{
    [Test]
    public void HinoAkhMornSoloStaysOutsideTheCenterStackRadius()
    {
        Assert.That(Natives.Data.Action(FruConstants.ActionId.AkhMornUsurperHit), Is.Not.Null);
        var stackRadius = Natives.Data.Action(FruConstants.ActionId.AkhMornUsurperHit)!.EffectRange;
        Assert.That(stackRadius, Is.EqualTo(FruHinoAkhMornPositions.StackShareRadius));
        var center = FruHinoAkhMornPositions.CenterStack;
        var hitbox = 0.5f;
        foreach (var solo in new[] { FruHinoAkhMornPositions.SoloMainTank, FruHinoAkhMornPositions.SoloOffTank })
        {
            var dist = Vector3.Distance(center, solo);
            Assert.That(dist, Is.GreaterThan(stackRadius + hitbox + FruHinoAkhMornPositions.MemberHitboxMargin), $"{solo}");
            var query = AoeQueryFor(FruConstants.ActionId.AkhMornUsurperHit, solo);
            Assert.That(query.SignedDistance(center), Is.GreaterThan(0f));
        }
    }

    private static AoeQuery AoeQueryFor(uint actionId, Vector3? at = null) =>
        new(actionId, new Placement(at ?? Vector3.Zero, 0));
}