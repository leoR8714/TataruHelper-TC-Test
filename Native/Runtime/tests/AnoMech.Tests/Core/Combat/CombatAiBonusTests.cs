using AnoMech.Core.Combat;

namespace AnoMech.Tests;

public sealed class CombatAiBonusTests
{
    [Test]
    public void BonusIsAppliedOnceToTheFinalRollAndRetainsHitFlagsAndOriginalEvidence()
    {
        var hit = new CombatHitResult(12345, true, true, new Dictionary<string, decimal> { ["finalAmount"] = 12345, ["variance"] = .99m });
        var bonus = new CombatAiBonus(2, 15);
        var damage = bonus.Apply(hit);
        var healing = bonus.Apply(hit, healing: true);
        Assert.That((damage.Amount, healing.Amount), Is.EqualTo((12591u, 14196u)));
        Assert.That(damage.EffectFlags, Is.EqualTo(hit.EffectFlags));
        Assert.That(damage.Steps["beforeAiBonus"], Is.EqualTo(hit.Amount));
        Assert.That(damage.Steps["aiDamageBonusPercent"], Is.EqualTo(2));
        Assert.That(healing.Steps["aiHealingBonusPercent"], Is.EqualTo(15));
        Assert.That(healing.Steps["finalAmount"], Is.EqualTo(healing.Amount));
        Assert.That(healing.Steps["variance"], Is.EqualTo(.99m));
        Assert.That(hit.Steps["finalAmount"], Is.EqualTo(12345));
        Assert.That(new CombatAiBonus(0, 15).Apply(hit), Is.SameAs(hit));
        Assert.That(new CombatAiBonus(5, 0).Apply(hit, healing: true), Is.SameAs(hit));
        Assert.That(bonus.Damage(0), Is.Zero);
        Assert.That(bonus.Healing(0), Is.Zero);
        Assert.Throws<InvalidOperationException>(() => bonus.Healing(0xFFFFFF));
    }

    [Test]
    public void RuntimeDefaultsStayAtThePublishedTwoAndFifteen()
    {
        CombatAiBonusRuntime.Reset();
        Assert.That((CombatAiBonusRuntime.DefaultDamagePercent, CombatAiBonusRuntime.DefaultHealingPercent), Is.EqualTo((2, 15)));
        Assert.That(CombatAiBonusRuntime.Current, Is.EqualTo(new CombatAiBonus(2, 15)));
        CombatAiBonusRuntime.Apply(0, 0);
        Assert.That(CombatAiBonusRuntime.Current, Is.EqualTo(new CombatAiBonus(0, 0)));
        CombatAiBonusRuntime.Reset();
    }
}
