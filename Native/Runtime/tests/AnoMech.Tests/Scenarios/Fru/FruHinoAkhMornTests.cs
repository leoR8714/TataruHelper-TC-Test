using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Tests;

public sealed class FruHinoAkhMornTests
{
    [Test]
    public void HinoAkhMornSoloStaysOutsideTheCenterStackRadius()
    {
        FakeGame.Install();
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

    [Test]
    public void HinoAkhMornSoloStandsOnEastOrWestAwayFromTheNorthCrystal()
    {
        var crystal = new Vector3(0, 0, -16);
        Assert.That(FruHinoAkhMornPositions.SoloMainTank.X, Is.GreaterThan(0f));
        Assert.That(FruHinoAkhMornPositions.SoloOffTank.X, Is.LessThan(0f));
        Assert.That(FruHinoAkhMornPositions.SoloMainTank.Z, Is.EqualTo(0f));
        Assert.That(FruHinoAkhMornPositions.SoloOffTank.Z, Is.EqualTo(0f));
        foreach (var solo in new[] { FruHinoAkhMornPositions.SoloMainTank, FruHinoAkhMornPositions.SoloOffTank })
            Assert.That(Vector3.Distance(crystal, solo), Is.GreaterThan(FruHinoAkhMornPositions.StackShareRadius + 8f), $"{solo}");
        Assert.That(FruHinoAkhMornPositions.DarklitAkhMorn(PartyRole.MainTank), Is.EqualTo(FruHinoAkhMornPositions.SoloMainTank));
        Assert.That(FruHinoAkhMornPositions.CrystallizeAkhMorn(PartyRole.OffTank), Is.EqualTo(FruHinoAkhMornPositions.SoloOffTank));
    }

    [Test]
    public void HinoDarklitMainTankSolosOnBAwayFromTheNorthCrystal()
    {
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), 2, 1079, new()
        {
            StopAt = 66f,
            Probe = p =>
            {
                if (p.Crossed(58.2f) && !p.Crossed(61.05f))
                {
                    var main = p.Member(PartyRole.MainTank)!.Position;
                    Assert.That(main.X, Is.GreaterThan(8f));
                    Assert.That(MathF.Abs(main.Z), Is.LessThan(1.5f));
                    Assert.That(Vector3.Distance(main, new Vector3(0, 0, -16)), Is.GreaterThan(12f));
                    foreach (var role in Enum.GetValues<PartyRole>().Where(role => role != PartyRole.MainTank))
                        Assert.That(p.Member(role)!.Position.Length(), Is.LessThan(2f), role.ToString());
                }
                if (!p.Crossed(65.2f)) return;
                Assert.That(p.Member(PartyRole.MainTank)!.Position.Length(), Is.LessThan(2.5f));
            }
        });
        Assert.That(run.Passed, run.ToString);
    }

    private static AoeQuery AoeQueryFor(uint actionId, Vector3? at = null) =>
        new(actionId, new Placement(at ?? Vector3.Zero, 0));
}