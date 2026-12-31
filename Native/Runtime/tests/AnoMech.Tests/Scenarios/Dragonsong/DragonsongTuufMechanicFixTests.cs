using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Dragonsong.P1Knights;
using AnoMech.Scenarios.Dragonsong.P2SanctityMeteors;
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
        Assert.That(plan.Path[0].Z, Is.EqualTo(plan.Path[1].Z).Within(1e-3f));
        Assert.That(plan.Path[1].Z, Is.EqualTo(plan.Path[2].Z).Within(1e-3f));
        Assert.That(plan.Path[2].Z, Is.EqualTo(plan.Path[3].Z).Within(1e-3f));
        Assert.That(MathF.Abs(plan.Path[0].Z), Is.EqualTo(15.0f).Within(1e-3f));
        Assert.That(MathF.Abs(plan.Path[0].X), Is.GreaterThan(MathF.Abs(plan.Path[1].X)));
        Assert.That(MathF.Abs(plan.Path[1].X), Is.GreaterThan(MathF.Abs(plan.Path[2].X)));
        Assert.That(MathF.Abs(plan.Path[2].X), Is.GreaterThan(MathF.Abs(plan.Path[3].X)));
        Assert.That(MathF.Abs(plan.Path[3].X), Is.LessThan(3.0f));
        Assert.That(plan.Path[4], Is.EqualTo(Vector3.Zero));
    }

    [Test]
    public void P1TuufFaithUnmoving_CoversFirstAndStaysOutForSecond()
    {
        var checkedCover = false;
        var checkedStayOut = false;
        var run = ScenarioRun.Execute(typeof(DragonsongP1KnightsScenario), 1, 42, new()
        {
            StopAt = 90.0f,
            Probe = p =>
            {
                if (p.Crossed(66.2f))
                {
                    var state = new DragonsongP1KnightsState(new Rng(42), new());
                    var cover = DragonsongConstants.Bearing(state.AdelphelBearing + 180f, 12.4f)
                        + DragonsongConstants.Bearing(state.FirstChargeBearing, 8.7f);
                    foreach (var role in Enum.GetValues<PartyRole>())
                    {
                        var pos = p.Member(role)!.Position;
                        Assert.That(Vector3.Distance(new Vector3(pos.X, 0, pos.Z), cover), Is.LessThan(2.5f), role.ToString());
                    }
                    checkedCover = true;
                }
                if (p.Crossed(89.0f))
                {
                    foreach (var role in Enum.GetValues<PartyRole>())
                    {
                        var pos = p.Member(role)!.Position;
                        Assert.That(new Vector2(pos.X, pos.Z).Length(), Is.GreaterThan(13.0f), $"{role} returned too early: {pos}");
                    }
                    checkedStayOut = true;
                }
            }
        });
        Assert.That(checkedCover && checkedStayOut, Is.True, run.ToString());
        Assert.That(run.Passed, Is.True, run.ToString());
    }

    [Test]
    public void P2TuufSanctity_PrepositionsToMeteorsHomeAfterLastSphere()
    {
        var moved = false;
        var lastSphere = DragonsongP2SanctityOfTheWardState.SphereAt(DragonsongP2SanctityOfTheWardState.SpheresPerKnight - 1);
        var run = ScenarioRun.Execute(typeof(DragonsongP2SanctityOfTheWardScenario), 1, 42, new()
        {
            Probe = p =>
            {
                if (!p.Crossed(lastSphere + 0.5f)) return;
                foreach (var role in Enum.GetValues<PartyRole>())
                {
                    var member = p.Member(role)!;
                    var dest = member.MoveDestination;
                    var home = DragonsongP2SanctityMeteorsTuufAi.HomeSpot(role);
                    var atHome = dest is { } d
                        ? Vector3.Distance(new Vector3(d.X, 0, d.Z), home) < 0.2f
                        : Vector3.Distance(new Vector3(member.Position.X, 0, member.Position.Z), home) < 0.5f;
                    Assert.That(atHome, Is.True, $"{role} did not preposition to {home} (pos={member.Position}, dest={dest})");
                }
                moved = true;
            }
        });
        Assert.That(moved, Is.True, run.ToString());
        Assert.That(run.Passed, Is.True, run.ToString());
    }

    [Test]
    public void P6TuufWrothFlames_ManualMarksSkipPlayerAndSwapAiSlotWhenAutoMarksDisabled()
    {
        var prevConfig = Plugin.Config;
        var prevBotControl = DebugBotControl.Enabled;
        var checkedMarks = false;
        try
        {
            var run = ScenarioRun.Execute(typeof(DragonsongP6WrothFlamesScenario), 1, 42, new()
            {
                PlayerRole = PartyRole.PhysRangedDps,
                Configure = cfg => cfg.AutomaticMarks = false,
                StopAt = DragonsongP6State.FlamesAt - 62f + 0.5f,
                Probe = p =>
                {
                    if (p.Crossed(DragonsongP6State.FlamesAt - 62f - 0.1f)) DebugBotControl.Enabled = false;
                    if (!p.Crossed(DragonsongP6State.FlamesAt - 62f + 0.2f)) return;
                    Assert.That(SimParty.AutomaticMarksEnabled, Is.False);
                    var player = p.Member(PartyRole.PhysRangedDps)!;
                    Assert.That(p.World.Party.CurrentMarkOf(player), Is.Null);
                    var markedAi = Enum.GetValues<PartyRole>()
                        .Where(r => r != PartyRole.PhysRangedDps)
                        .Count(r => p.World.Party.CurrentMarkOf(p.Member(r)!) != null);
                    Assert.That(markedAi, Is.EqualTo(7));
                    checkedMarks = true;
                }
            });
            Assert.That(checkedMarks, Is.True, run.ToString());
            Assert.That(run.Passed, Is.True, run.ToString());
        }
        finally
        {
            DebugBotControl.Enabled = prevBotControl;
            DalamudServices.Install(nameof(Plugin.Config), prevConfig);
        }
    }

    [Test]
    public void P6TuufApplyManualFlameMark_SwapsPlayerWithChosenSameTypeSlot()
    {
        var prevConfig = Plugin.Config;
        var prevBotControl = DebugBotControl.Enabled;
        try
        {
            var state = new DragonsongP6State(new Rng(42), tuuf: true);
            var spreads = state.Spreading;
            var playerRole = spreads[0];
            var swapped = false;
            var run = ScenarioRun.Execute(typeof(DragonsongP6WrothFlamesScenario), 1, 42, new()
            {
                PlayerRole = playerRole,
                Configure = cfg => cfg.AutomaticMarks = false,
                StopAt = DragonsongP6State.FlamesAt - 62f + 0.5f,
                Probe = p =>
                {
                    if (p.Crossed(DragonsongP6State.FlamesAt - 62f - 0.1f)) DebugBotControl.Enabled = false;
                    if (!p.Crossed(DragonsongP6State.FlamesAt - 62f + 0.2f)) return;
                    var plan = DragonsongP6TuufAi.PlanAkhMorn(state, null, false);
                    var original = new Dictionary<PartyRole, Vector3>(plan.Flames);
                    var ordered = original.Where(kv => spreads.Contains(kv.Key)).OrderBy(kv => kv.Value.X).ToArray();
                    var targetIdx = ordered[0].Key == playerRole ? 3 : 0;
                    var targetSign = Sign.Attack1 + targetIdx;
                    var expectedSpot = ordered[targetIdx].Value;
                    var otherRole = ordered[targetIdx].Key;
                    var player = p.Member(playerRole)!;
                    p.World.Party.ToggleMark(targetSign, player.Proxy!);
                    DragonsongP6TuufAi.ApplyManualFlameMark(p.World, state, plan.Flames);
                    Assert.That(plan.Flames[playerRole], Is.EqualTo(expectedSpot));
                    Assert.That(plan.Flames[otherRole], Is.EqualTo(original[playerRole]));
                    swapped = true;
                }
            });
            Assert.That(swapped, Is.True, run.ToString());
            Assert.That(run.Passed, Is.True, run.ToString());
        }
        finally
        {
            DebugBotControl.Enabled = prevBotControl;
            DalamudServices.Install(nameof(Plugin.Config), prevConfig);
        }
    }
}
