using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Dragonsong.P2SanctityOfTheWard;
using AnoMech.Scenarios.Dragonsong.P6Dragons;
using NUnit.Framework;

namespace AnoMech.Tests;

public sealed class DragonsongTuufMechanicFixTests
{
    [Test]
    public void P2SanctitySeverSides_SwapsWrongHolderPartnerInGroupOne()
    {
        var east = DragonsongP2SanctityOfTheWardTuufAi.SeverSides(PartyRole.MainTank, PartyRole.PhysRangedDps, knightEast: true);
        Assert.That(east[PartyRole.MainTank], Is.False);
        Assert.That(east[PartyRole.PhysRangedDps], Is.True);
        Assert.That(east[PartyRole.CasterDps], Is.False);
        Assert.That(east[PartyRole.OffTank], Is.True);
    }

    [Test]
    public void P2SanctitySeverSides_SwapsWrongHolderPartnerInGroupTwo()
    {
        var east = DragonsongP2SanctityOfTheWardTuufAi.SeverSides(PartyRole.CasterDps, PartyRole.OffTank, knightEast: true);
        Assert.That(east[PartyRole.CasterDps], Is.False);
        Assert.That(east[PartyRole.OffTank], Is.True);
        Assert.That(east[PartyRole.PhysRangedDps], Is.True);
        Assert.That(east[PartyRole.MainTank], Is.False);
    }

    [Test]
    public void P3AndP5Actions_DelayGroundOmens()
    {
        Assert.That(DragonsongActions.Geirskogul.Cast.OmenDelay, Is.EqualTo(3.2f).Within(1e-3f));
        Assert.That(DragonsongActions.EmptyDimension.Cast.OmenDelay, Is.EqualTo(4.2f).Within(1e-3f));
    }

    [Test]
    public void P5DragonNameIds_MatchVedrfolnirAndVidofnir()
    {
        Assert.That(DragonsongConstants.BNpcNameId.Vedrfolnir, Is.EqualTo(11314u));
        Assert.That(DragonsongConstants.BNpcNameId.Vidofnir, Is.EqualTo(3984u));
    }

    [Test]
    public void P6TuufWrothFlames_FollowsLShapedPath()
    {
        var run = ScenarioRun.Execute(typeof(DragonsongP6WrothFlamesScenario), 1, 42);
        Assert.That(run.Passed, Is.True, run.ToString());
        var state = new DragonsongP6State(new Rng(42), tuuf: true);
        var plan = DragonsongP6TuufAi.PlanAkhMorn(state, local: null, requireThirdExit: false);
        Assert.That(plan.Path.Count, Is.EqualTo(5));
        Assert.That(plan.Path[0].X, Is.EqualTo(plan.Path[1].X).Within(1e-3f));
        Assert.That(plan.Path[1].Z, Is.EqualTo(plan.Path[2].Z).Within(1e-3f));
        Assert.That(plan.Path[2].Z, Is.EqualTo(plan.Path[3].Z).Within(1e-3f));
        Assert.That(Vector3.Distance(plan.Path[0], plan.Path[1]), Is.GreaterThanOrEqualTo(6.0f));
        Assert.That(Vector3.Distance(plan.Path[1], plan.Path[2]), Is.GreaterThanOrEqualTo(6.0f));
        Assert.That(Vector3.Distance(plan.Path[2], plan.Path[3]), Is.GreaterThanOrEqualTo(6.0f));
        Assert.That(plan.Path[4], Is.EqualTo(Vector3.Zero));
    }
}
