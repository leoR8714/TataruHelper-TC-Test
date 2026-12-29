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
    public void HinoCrystallizeSoaksTheDiagramSlotOfEachAttackMark([Values(1079, 7)] int seed)
    {
        var soaked = new Dictionary<Sign, Vector3>();
        var hadFang = new HashSet<PartyRole>();
        Vector3[] lastPuddles = [];
        var anchors = FruP4CrystallizeTimeHinoAi.DiagramSlots;
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 1, seed, new()
        {
            StopAt = 46f,
            Probe = p =>
            {
                var puddles = p.World.Children.OfType<SimEventObject>()
                    .Where(e => e.IsActive && e.EObjRowId == FruConstants.EObjId.DragonPuddle)
                    .Select(e => e.Position).ToArray();
                foreach (var role in Seats)
                {
                    if (p.Member(role) is not { } member) continue;
                    if (member.HasStatus(FruConstants.StatusId.Wyrmfang)) hadFang.Add(role);
                    if (!hadFang.Contains(role) || member.HasStatus(FruConstants.StatusId.Wyrmfang)) continue;
                    Sign? marked = null;
                    foreach (var mark in AttackMarks)
                        if (p.World.Party.HasMark(mark, member)) marked = mark;
                    var pool = lastPuddles.Length == 4 ? lastPuddles : puddles;
                    if (marked is not { } sign || soaked.ContainsKey(sign) || pool.Length == 0) continue;
                    soaked[sign] = pool.OrderBy(puddle => Vector3.DistanceSquared(member.Position, puddle)).First();
                }
                if (puddles.Length == 4) lastPuddles = puddles;
            }
        });
        Assert.That(run.Passed, run.ToString);
        Assert.That(soaked.Keys, Is.EquivalentTo(AttackMarks), run.ToString);
        foreach (var sign in AttackMarks)
        {
            var slot = anchors[sign - Sign.Attack1];
            var nearest = anchors.OrderBy(anchor => Vector3.DistanceSquared(soaked[sign], anchor)).First();
            Assert.That(nearest, Is.EqualTo(slot), $"{sign} soaked {soaked[sign]}");
        }
    }

    [Test]
    public void HinoPuddleSlotsFollowTheDiagramWhenEastWestOrderDiffers()
    {
        var puddles = new Dictionary<PartyRole, Vector3>
        {
            [PartyRole.MainTank] = new(11f, 0f, 4f),
            [PartyRole.OffTank] = new(13f, 0f, 8f),
            [PartyRole.MeleeDpsA] = new(-8f, 0f, 9f),
            [PartyRole.MeleeDpsB] = new(-12f, 0f, -1f),
        };
        var assigned = FruP4CrystallizeTimeHinoAi.AssignCatchers(puddles);
        Assert.That(assigned, Is.EqualTo(new[] { PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB }));
        var eastWest = puddles.OrderByDescending(pair => pair.Value.X).Select(pair => pair.Key).ToArray();
        Assert.That(eastWest[0], Is.EqualTo(PartyRole.OffTank));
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
        if (member.HasStatus(FruConstants.StatusId.DarkBlizzardWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack2;
        if (member.HasStatus(FruConstants.StatusId.DarkWaterWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack3;
        if (member.HasStatus(FruConstants.StatusId.DarkEruptionWaiting) && member.HasStatus(FruConstants.StatusId.Wyrmfang)) return Sign.Attack4;
        return null;
    }
}
