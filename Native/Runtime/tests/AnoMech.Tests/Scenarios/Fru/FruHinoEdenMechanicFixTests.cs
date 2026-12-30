using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.Encounter;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Tests;

public sealed class FruHinoEdenMechanicFixTests
{
    private static readonly PartyRole[] Seats = Enum.GetValues<PartyRole>();

    [Test]
    public void HinoApocalypseSpiritTakerSpreadMatchesDiagram([Values(1, 7, 1079)] int seed)
    {
        var checkedSpread = false;
        var state = new FruP3ApocalypseState(new AnoMech.Scenarios.Rng(seed), new());
        var thGroup = AssignHinoApocalypseGroups(state);
        var run = ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), 1, seed, new()
        {
            Probe = p =>
            {
                if (!p.Crossed(24.75f)) return;
                foreach (var isTh in new[] { true, false })
                {
                    var anchor = isTh
                        ? (FruPositioning.Clock(7, 10f) + FruPositioning.Clock(0, 10f)) * 0.5f
                        : (FruPositioning.Clock(3, 10f) + FruPositioning.Clock(4, 10f)) * 0.5f;
                    var outward = Vector3.Normalize(anchor);
                    var clockwise = new Vector3(-outward.Z, 0, outward.X);
                    var members = Seats.Where(r => thGroup[(int)r] == isTh).OrderBy(ApocalypseZPriority).ToArray();
                    for (var i = 0; i < members.Length; i++)
                    {
                        var pos = p.Member(members[i])!.Position;
                        var along = Vector3.Dot(pos, outward);
                        var across = Vector3.Dot(pos, clockwise);
                        if (i < 2)
                            Assert.That(along, Is.LessThan(9.5f), $"{members[i]} inner along={along}");
                        else
                            Assert.That(along, Is.GreaterThan(9.5f), $"{members[i]} outer along={along}");
                        if (i % 2 == 0)
                            Assert.That(across, Is.GreaterThan(2f), $"{members[i]} clockwise across={across}");
                        else
                            Assert.That(across, Is.LessThan(-2f), $"{members[i]} counter-clockwise across={across}");
                    }
                }
                checkedSpread = true;
            }
        });
        Assert.That(checkedSpread, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoApocalypseUsesAnchiKijunMarkersForThAndDps()
    {
        var checkedMarkers = false;
        var state = new FruP3ApocalypseState(new AnoMech.Scenarios.Rng(1079), new() { Rotation = 2, Clockwise = true });
        var thGroup = AssignHinoApocalypseGroups(state);
        var run = ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), 1, 1079, new()
        {
            Overrides = o =>
            {
                var opt = (FruP3ApocalypseStateOverrides)o;
                opt.Rotation = 2;
                opt.Clockwise = true;
            },
            Probe = p =>
            {
                if (!p.Crossed(35.9f)) return;
                // BD clockwise -> safe pair is marker 1 (NE: +X, -Z) for TH and marker 3 (SW: -X, +Z) for DPS.
                foreach (var isTh in new[] { true, false })
                {
                    var outer = Seats.Where(r => thGroup[(int)r] == isTh).OrderBy(ApocalypseZPriority).Skip(2).ToArray();
                    foreach (var role in outer)
                    {
                        var pos = p.Member(role)!.Position;
                        if (isTh)
                        {
                            Assert.That(pos.X, Is.GreaterThan(5f), $"{role} {pos}");
                            Assert.That(pos.Z, Is.LessThan(-5f), $"{role} {pos}");
                        }
                        else
                        {
                            Assert.That(pos.X, Is.LessThan(-5f), $"{role} {pos}");
                            Assert.That(pos.Z, Is.GreaterThan(5f), $"{role} {pos}");
                        }
                    }
                }
                checkedMarkers = true;
            }
        });
        Assert.That(checkedMarkers, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoRelativityMatchesMacroLeftRightSides([Values(7, 1079)] int seed)
    {
        var checkedSides = false;
        var state = new FruP3UltimateRelativityState(new AnoMech.Scenarios.Rng(seed), new());
        var medSupport = Seats.Single(r => state.Debuff(r) == RelativityDebuff.MediumSupport);
        var medDps = Seats.Single(r => state.Debuff(r) == RelativityDebuff.MediumDps);
        var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), 1, seed, new()
        {
            StopAt = 59.5f,
            Probe = p =>
            {
                if (!p.Crossed(32.7f)) return;
                Assert.That(Vector3.Dot(Vector3.Normalize(p.Member(medSupport)!.Position), state.Direction(2)), Is.GreaterThan(0.95f));
                Assert.That(Vector3.Dot(Vector3.Normalize(p.Member(medDps)!.Position), state.Direction(6)), Is.GreaterThan(0.95f));
                checkedSides = true;
            }
        });
        Assert.That(checkedSides, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoLightRampantFollowsHinoHammerPriorityAndPasses([Values(1, 7, 42, 1079)] int seed)
    {
        var checkedHammer = false;
        var hinoOrder = new[] { 3, 4, 1, 2, 5, 6, 7, 8 };
        var state = new FruP2LightRampantState(new AnoMech.Scenarios.Rng(seed), PartyRole.MainTank, new(), hinoChains: true);
        var baits = state.HammerBaiters.OrderBy(r => hinoOrder[(int)r]).ToArray();
        var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), 1, seed, new()
        {
            Probe = p =>
            {
                if (!p.Crossed(15.2f)) return;
                Assert.That(p.Member(baits[0])!.Position.Z, Is.LessThan(0f), $"{baits[0]} should start north");
                Assert.That(p.Member(baits[1])!.Position.Z, Is.GreaterThan(0f), $"{baits[1]} should start south");
                checkedHammer = true;
            }
        });
        Assert.That(checkedHammer, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void HinoParadiseLightFirstSplitsCleaveAndBusterAcrossTanks([Range(0, 2)] int rotation, [Values] bool eastSecond)
    {
        var checkedFirst = false;
        var checkedSecond = false;
        var run = ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 1, 1079, new()
        {
            StopAt = 24f,
            Overrides = o =>
            {
                var opt = (FruP5ParadiseRegainedStateOverrides)o;
                opt.Rotation = rotation;
                opt.DarkFirst = false;
                opt.EastSecond = eastSecond;
            },
            Probe = p =>
            {
                if (p.Crossed(FruP5ParadiseRegainedState.TowerHitAt(0) - .05f))
                {
                    var otDist = p.Member(PartyRole.OffTank)!.Position.Length();
                    foreach (var role in Seats.Where(r => r != PartyRole.OffTank))
                        Assert.That(otDist, Is.GreaterThan(p.Member(role)!.Position.Length()), $"Wing 1 OT ({otDist}) must be farthest vs {role}");
                    checkedFirst = true;
                }
                if (p.Crossed(FruP5ParadiseRegainedState.TowerHitAt(1) - .05f))
                {
                    var mtDist = p.Member(PartyRole.MainTank)!.Position.Length();
                    foreach (var role in Seats.Where(r => r != PartyRole.MainTank))
                        Assert.That(mtDist, Is.LessThan(p.Member(role)!.Position.Length()), $"Wing 2 MT ({mtDist}) must be nearest vs {role}");
                    checkedSecond = true;
                }
            }
        });
        Assert.That(checkedFirst && checkedSecond, Is.True, run.ToString());
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void FulgentFirstGlowOnRightUsesUnrotatedOrigin([Range(0, 3)] int position, [Range(0, 3)] int rotation, [Values] bool mirrored)
    {
        var state = new FruP5FulgentBladeState(new AnoMech.Scenarios.Rng(7), new()
        {
            PositionIndex = position,
            RotationIndex = rotation,
            Mirrored = mirrored,
        });
        var mid = (state.Seam(0, 0).Position + state.Seam(0, 1).Position) * 0.5f;
        var outward = Vector3.Normalize(state.Origin);
        var right = new Vector3(-outward.Z, 0f, outward.X);
        Assert.That(state.FirstGlowOnRight, Is.EqualTo(Vector3.Dot(mid - state.Origin, right) >= 0f));
    }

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

    private static bool[] AssignHinoApocalypseGroups(FruP3ApocalypseState state)
    {
        var th = new bool[8];
        for (var i = 0; i < 8; i++) th[i] = i < 4;
        int[] Leavers(int start) => Enumerable.Range(0, 4)
            .Where(d => Enumerable.Range(start, 4).Count(i => state.WaterDurations[i] == d) == 2)
            .Select(d => Enumerable.Range(start, 4).Where(i => state.WaterDurations[i] == d).OrderBy(s => s).First())
            .Order()
            .ToArray();
        var supports = Leavers(0);
        var dps = Leavers(4);
        var count = Math.Min(supports.Length, dps.Length);
        for (var i = 0; i < count; i++)
        {
            th[supports[i]] = false;
            th[dps[i]] = true;
        }
        return th;
    }

    private static int ApocalypseZPriority(PartyRole role) => role switch
    {
        PartyRole.MeleeDpsA => 0,
        PartyRole.MeleeDpsB => 1,
        PartyRole.MainTank => 2,
        PartyRole.OffTank => 3,
        PartyRole.PhysRangedDps => 4,
        PartyRole.RegenHealer => 5,
        PartyRole.CasterDps => 6,
        _ => 7,
    };
}
