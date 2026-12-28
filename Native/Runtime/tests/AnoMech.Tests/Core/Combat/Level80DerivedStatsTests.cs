using AnoMech.Core.Combat;

namespace AnoMech.Tests.Core.Combat;

public sealed class Level80DerivedStatsTests
{
    [Test]
    public void Level80HealthAndHealerManaUseTheSharedI475Constants()
    {
        Assert.That(Level80DerivedStats.MaxHealth(340, 100, tank: false), Is.EqualTo(2000u));
        Assert.That(Level80DerivedStats.MaxHealth(500, 100, tank: true), Is.EqualTo(6256u));
        Assert.That(Level80DerivedStats.HealerManaPerTick(340), Is.EqualTo(200));
        Assert.That(Level80DerivedStats.HealerManaPerTick(1640), Is.EqualTo(350));
        Assert.Throws<ArgumentOutOfRangeException>(() => Level80DerivedStats.MaxHealth(339, 100, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => Level80DerivedStats.HealerManaPerTick(339));
    }
}
