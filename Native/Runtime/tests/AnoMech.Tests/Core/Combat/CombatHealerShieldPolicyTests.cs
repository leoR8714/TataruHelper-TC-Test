using System;
using AnoMech.Core.Combat;

namespace AnoMech.Tests.Core.Combat;

public sealed class CombatHealerShieldPolicyTests
{
    private static CombatShieldEntry Layer(uint status, uint remaining) =>
        new(new(new(Guid.Parse("11111111-1111-1111-1111-111111111111"), 1,
            Guid.Parse("22222222-2222-2222-2222-222222222222"), 1),
            Guid.Parse("33333333-3333-3333-3333-333333333333"), status), remaining, 30, "test");

    [Test]
    public void SagePartyShieldsReplaceEqualOrWeakerSameFamilyLayers()
    {
        Assert.That(CombatHealerShieldPolicy.Allows(2607, 400, [Layer(2607, 300)]), Is.True);
        Assert.That(CombatHealerShieldPolicy.Allows(2607, 200, [Layer(2607, 300)]), Is.False);
        Assert.That(CombatHealerShieldPolicy.Allows(2609, 500, [Layer(297, 400)]), Is.True);
        Assert.That(CombatHealerShieldPolicy.Allows(297, 500, [Layer(2607, 100)]), Is.False);
        Assert.That(CombatHealerShieldPolicy.Replaces(2607, 297), Is.True);
        Assert.That(CombatHealerShieldPolicy.Eukrasian(2607), Is.True);
        Assert.That(CombatHealerShieldPolicy.Managed(1918), Is.True);
    }
}
