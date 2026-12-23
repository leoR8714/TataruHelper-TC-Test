using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public sealed class FruHinoCrystallizeReturnTests
{
    private static readonly PartyRole[] Seats = Enum.GetValues<PartyRole>();

    [Test]
    public void HinoCrystallizeRecordsTheCenterYAndResistsOnlyTheFirstWing([Values] CrystallizeCorner corner)
    {
        var saved = new Vector3[8];
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 1, 1079, new()
        {
            StopAt = 70f,
            Overrides = o => ((FruP4CrystallizeTimeStateOverrides)o).Corner = corner,
            Probe = p =>
            {
                Vector3 At(PartyRole role) => p.Member(role)!.Position;
                if (p.Crossed(41.4f))
                    CheckBrief(p, "時間結晶 · Y 字回返", (role, text) =>
                    {
                        Assert.That(text, Does.Contain("雙坦在前"));
                        if (role == MainTank) Assert.That(text, Does.Contain("左前"));
                        else if (role == OffTank) Assert.That(text, Does.Contain("右前"));
                        else Assert.That(text, Does.Contain("中線"));
                    });
                if (p.Crossed(44.8f))
                {
                    foreach (var role in Seats) saved[(int)role] = At(role);
                    var front = (At(MainTank) + At(OffTank)) / 2;
                    var north = corner is CrystallizeCorner.NW or CrystallizeCorner.NE;
                    Assert.That(Vector3.Distance(At(MainTank), At(OffTank)), Is.GreaterThan(11.5f));
                    Assert.That(front.Length(), Is.GreaterThan(7f));
                    Assert.That(front.Z * (north ? -1 : 1), Is.GreaterThan(7f));
                    foreach (var role in Seats.Where(role => !role.IsTank()))
                    {
                        Assert.That(MathF.Abs(At(role).X), Is.LessThan(.6f), role.ToString());
                        Assert.That(At(role).Z * (north ? -1 : 1), Is.InRange(2.8f, 4.2f), role.ToString());
                    }
                }
                if (p.Crossed(51.2f))
                    foreach (var role in Seats)
                        Assert.That(p.Member(role)!.HasConfirmedKnockbackImmunity, Is.True, $"{role} before return");
                if (p.Crossed(53.8f) || p.Crossed(57.8f))
                    foreach (var role in Seats)
                        Assert.That(Vector3.Distance(At(role), saved[(int)role]), Is.LessThan(.2f), $"{role} at {p.Time}");
                if (p.Crossed(57.2f))
                    foreach (var role in Seats)
                        Assert.That(p.Member(role)!.HasConfirmedKnockbackImmunity, Is.False, $"{role} before second wing");
                if (p.Crossed(60.7f))
                    foreach (var role in Seats)
                        Assert.That(Vector3.Distance(At(role), saved[(int)role]), Is.EqualTo(20).Within(.4f), $"{role}");
                if (p.Crossed(68.95f))
                {
                    Assert.That(At(OffTank).X, Is.LessThan(-8f));
                    Assert.That(MathF.Abs(At(OffTank).Z), Is.LessThan(1.5f));
                    Assert.That(Seats.Where(role => role != OffTank).All(role => At(role).Length() < 2f), Is.True);
                }
            }
        });
        Assert.That(run.Passed, run.ToString);
    }

    private static void CheckBrief(ScenarioProbe probe, string title, Action<PartyRole, string> check)
    {
        int seen = 0;
        probe.World.Teaching.DrainBriefings((_, _, current, text) =>
        {
            if (current != title) return;
            foreach (var seat in Seats)
            {
                var instruction = text(seat);
                Assert.That(instruction, Is.Not.Empty);
                check(seat, instruction);
                seen++;
            }
        });
        Assert.That(seen, Is.EqualTo(8), title);
    }
}
