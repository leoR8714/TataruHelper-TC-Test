using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong.P2StrengthOfTheWard;

namespace AnoMech.Tests;

public sealed class GlobalDamageReductionTests
{
    [Test]
    public void DefaultReductionScalesPartyHitsAndSkipsPiercingOrEnemies()
    {
        var (fake, game, combat) = DragonsongTankingTests.Start(new DragonsongP2StrengthOfTheWardScenario());
        using var _ = game;
        DragonsongTankingTests.RunTo(fake, game, combat, 0.3f);
        var tank = game.World.Party.Get(PartyRole.MainTank)!;
        var boss = DragonsongTankingTests.Thordan(game);
        var hit = new IncomingHit(10000, 10000, 10000, 10000) { CasterAndHealer = 10000 };
        Assert.That(Plugin.Config.AiTankReductionPercent, Is.EqualTo(10));
        Assert.That(GlobalDamageReduction.Adjust(tank, hit, 10000), Is.EqualTo(9000).Within(.01));
        Plugin.Config.AiTankReductionPercent = 0;
        Assert.That(GlobalDamageReduction.Adjust(tank, hit, 10000), Is.EqualTo(10000).Within(.01));
        Plugin.Config.AiTankReductionPercent = 100;
        Assert.That(GlobalDamageReduction.Adjust(tank, hit, 10000), Is.Zero);
        Assert.That(IncomingDamage.Taken(tank, hit, DamageKind.Magic, new Rng(12), true), Is.Zero);
        Assert.That(GlobalDamageReduction.Adjust(tank, hit with { PiercesTankProtection = true }, 10000), Is.EqualTo(10000));
        Assert.That(GlobalDamageReduction.Adjust(boss, hit, 10000), Is.EqualTo(10000));
    }
}
