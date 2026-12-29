using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Tests;

public sealed class FruHinoEdenMechanicFixTests
{
    private static readonly PartyRole[] Seats = Enum.GetValues<PartyRole>();

    [Test]
    public void RelativityRemovesDelightHourglassesAfterTheMechanic([Values(0, 1)] int strat)
    {
        var seen = false;
        var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), strat, 1079, new()
        {
            StopAt = 61f,
            Probe = p =>
            {
                var glasses = Hourglasses(p.World);
                if (p.Crossed(13f))
                {
                    Assert.That(glasses, Has.Length.EqualTo(8));
                    seen = true;
                }
                if (p.Time >= 60.3f)
                    Assert.That(Hourglasses(p.World), Is.Empty);
            }
        });
        Assert.That(seen, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoCrystallizeMarksBluesByDebuffAndClearsAfterCleanse()
    {
        var marked = false;
        var cleared = false;
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 1, 1079, new()
        {
            StopAt = 53f,
            Probe = p =>
            {
                if (p.Crossed(12.2f))
                {
                    foreach (var role in Seats)
                    {
                        var member = p.Member(role)!;
                        var sign = AttackOf(member);
                        if (sign is { } attack)
                            Assert.That(p.World.Party.HasMark(attack, member), Is.True, role.ToString());
                        else
                            Assert.That(AttackMarks.Any(mark => p.World.Party.HasMark(mark, member)), Is.False, role.ToString());
                    }
                    marked = true;
                }
                if (p.Time >= 52.1f)
                {
                    foreach (var role in Seats)
                        Assert.That(AttackMarks.Any(mark => p.World.Party.HasMark(mark, p.Member(role)!)), Is.False, role.ToString());
                    cleared = true;
                }
            }
        });
        Assert.That(marked && cleared, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void CnCrystallizeDoesNotAutoMarkBluePuddles()
    {
        var checkedMarks = false;
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 0, 1079, new()
        {
            StopAt = 13f,
            Probe = p =>
            {
                if (!p.Crossed(12.2f)) return;
                foreach (var role in Seats)
                    Assert.That(AttackMarks.Any(mark => p.World.Party.HasMark(mark, p.Member(role)!)), Is.False, role.ToString());
                checkedMarks = true;
            }
        });
        Assert.That(checkedMarks, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoParadiseBaitsTheFirstWingOppositeTheFirstTower([Range(0, 2)] int rotation, [Values] bool darkFirst)
    {
        var checkedStand = false;
        var run = ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 1, 1079, new()
        {
            StopAt = 16f,
            Overrides = o =>
            {
                var opt = (FruP5ParadiseRegainedStateOverrides)o;
                opt.Rotation = rotation;
                opt.DarkFirst = darkFirst;
            },
            Probe = p =>
            {
                if (!p.Crossed(15.4f)) return;
                var state = new FruP5ParadiseRegainedState(new AnoMech.Scenarios.Rng(1079), new() { Rotation = rotation, DarkFirst = darkFirst });
                var tower = state.TowerPosition(0);
                var tank = p.Member(PartyRole.MainTank)!;
                Assert.That(Vector3.Dot(tank.Position, tower), Is.LessThan(-20f), tank.Position.ToString());
                checkedStand = true;
            }
        });
        Assert.That(checkedStand, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoParadiseSendsRangedToTheSafeLaterTowerBeforeTheFirstCleave(
        [Range(0, 2)] int rotation, [Values] bool darkFirst, [Values] bool eastSecond)
    {
        var checkedCleave = false;
        var checkedMelee = false;
        var run = ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 1, 1079, new()
        {
            StopAt = 23.2f,
            Overrides = o =>
            {
                var opt = (FruP5ParadiseRegainedStateOverrides)o;
                opt.Rotation = rotation;
                opt.DarkFirst = darkFirst;
                opt.EastSecond = eastSecond;
            },
            Probe = p =>
            {
                var state = new FruP5ParadiseRegainedState(new AnoMech.Scenarios.Rng(1079),
                    new() { Rotation = rotation, DarkFirst = darkFirst, EastSecond = eastSecond });
                var safeTower = SafeLaterTower(state);
                var otherTower = safeTower == 1 ? 2 : 1;
                var safeAt = state.TowerPosition(safeTower);
                var otherAt = state.TowerPosition(otherTower);
                if (p.Crossed(FruP5ParadiseRegainedState.TowerHitAt(0) - .05f))
                {
                    foreach (var role in new[] { PartyRole.PhysRangedDps, PartyRole.CasterDps })
                        Assert.That(Vector3.Distance(p.Member(role)!.Position, safeAt),
                            Is.LessThanOrEqualTo(FruP5ParadiseRegainedState.TowerRadius),
                            $"{role} {p.Member(role)!.Position} safe {safeAt}");
                    foreach (var role in new[] { PartyRole.MeleeDpsA, PartyRole.MeleeDpsB })
                        Assert.That(Vector3.Distance(p.Member(role)!.Position, otherAt),
                            Is.GreaterThan(FruP5ParadiseRegainedState.TowerRadius),
                            $"{role} entered {otherAt} before the first cleave");
                    checkedCleave = true;
                }
                if (p.Crossed(FruP5ParadiseRegainedState.TowerHitAt(safeTower) - .05f))
                {
                    foreach (var role in new[] { PartyRole.PhysRangedDps, PartyRole.CasterDps })
                        Assert.That(Vector3.Distance(p.Member(role)!.Position, safeAt),
                            Is.LessThanOrEqualTo(FruP5ParadiseRegainedState.TowerRadius),
                            $"{role} {p.Member(role)!.Position} safe {safeAt}");
                }
                if (p.Crossed(FruP5ParadiseRegainedState.TowerHitAt(otherTower) - .05f))
                {
                    foreach (var role in new[] { PartyRole.MeleeDpsA, PartyRole.MeleeDpsB })
                        Assert.That(Vector3.Distance(p.Member(role)!.Position, otherAt),
                            Is.LessThanOrEqualTo(FruP5ParadiseRegainedState.TowerRadius),
                            $"{role} {p.Member(role)!.Position} other {otherAt}");
                    checkedMelee = true;
                }
            }
        });
        Assert.That(checkedCleave && checkedMelee, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void CnParadiseKeepsTheFirstWingTankOffTheOppositeTowerSpot()
    {
        var checkedStand = false;
        var run = ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 0, 1079, new()
        {
            StopAt = 16f,
            Overrides = o => ((FruP5ParadiseRegainedStateOverrides)o).Rotation = 0,
            Probe = p =>
            {
                if (!p.Crossed(15.4f)) return;
                var tank = p.Member(PartyRole.MainTank)!;
                Assert.That(MathF.Abs(tank.Position.X), Is.GreaterThan(4f), tank.Position.ToString());
                checkedStand = true;
            }
        });
        Assert.That(checkedStand, Is.True, run.ToString);
        Assert.That(run.Passed, run.ToString);
    }

    private static readonly Sign[] AttackMarks = [Sign.Attack1, Sign.Attack2, Sign.Attack3, Sign.Attack4];

    private static SimEnemy[] Hourglasses(SimWorld world) =>
        world.Children.OfType<SimEnemy>().Where(enemy => enemy.IsActive && enemy.BNpcBaseId == FruConstants.BNpcBaseId.SorrowsHourglassP3).ToArray();

    private static Sign? AttackOf(SimCharacter member)
    {
        if (member.HasStatus(FruConstants.StatusId.UnholyDarknessWaiting)) return Sign.Attack1;
        if (member.HasStatus(FruConstants.StatusId.DarkWaterWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack2;
        if (member.HasStatus(FruConstants.StatusId.DarkBlizzardWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack3;
        if (member.HasStatus(FruConstants.StatusId.DarkEruptionWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack4;
        return null;
    }

    private static int SafeLaterTower(FruP5ParadiseRegainedState state)
    {
        var safeWest = state.DarkFirst;
        var tower1West = !state.EastSecond;
        return safeWest == tower1West ? 1 : 2;
    }
}
