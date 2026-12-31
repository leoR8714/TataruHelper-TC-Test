using System.Text.Json;
using AnoMech.Multiplayer;
using Moniqi.Control.Protocol;

namespace AnoMech.Tests;

[NonParallelizable]
public sealed class RoomAiBonusTests
{
    private static AiBonusSettings Settings(int damage, int healing) =>
        new() { damagePercent = damage, healingPercent = healing };

    [Test]
    public void LobbyWirePreservesZeroAndDropsIncompleteOrInvalidPairs()
    {
        var session = new MultiplayerSession { HostId = Guid.NewGuid(), AiBonuses = Settings(0, 100) };
        var wire = JsonSerializer.Serialize<MpMessage>(session.ToMessage());
        var message = (LobbyStateMessage)JsonSerializer.Deserialize<MpMessage>(wire)!;
        var guest = new MultiplayerSession();
        guest.ApplyLobbyState(message);
        Assert.That(guest.AiBonuses, Is.Not.Null);
        Assert.That(guest.AiBonuses!.damagePercent, Is.Zero);
        Assert.That(guest.AiBonuses.healingPercent, Is.EqualTo(100));
        foreach (var invalid in new[]
        {
            message with { AiDamageBonusPercent = null }, message with { AiHealingBonusPercent = null },
            message with { AiDamageBonusPercent = -1 }, message with { AiHealingBonusPercent = 101 },
            message with { AiHealingPriority = -1 }, message with { AiHealingPriority = 5 },
            message with { AiDamageBonusPercent = null, AiHealingBonusPercent = null },
        })
        {
            guest.ApplyLobbyState(message);
            guest.ApplyLobbyState(invalid);
            Assert.That(guest.AiBonuses, Is.Null, "Do not reuse a stale or partial room override.");
        }
        Assert.That(JsonSerializer.Serialize<MpMessage>(guest.ToMessage()), Does.Not.Contain("BonusPercent"));
    }

    [Test]
    public void AssistWireDistinguishesDisabledFromMissingAndInvalidSettings()
    {
        var host = new MultiplayerSession { HostId = Guid.NewGuid(), AutomaticMarks = false,
            AiBonuses = new() { damagePercent = 15, healingPercent = 0, tankReductionPercent = 0 } };
        var wire = JsonSerializer.Serialize<MpMessage>(host.ToMessage());
        var message = (LobbyStateMessage)JsonSerializer.Deserialize<MpMessage>(wire)!;
        var guest = new MultiplayerSession();
        guest.ApplyLobbyState(message);
        Assert.That(guest.AutomaticMarks, Is.False);
        Assert.That(guest.AiBonuses?.tankReductionPercent, Is.Zero);
        foreach (var invalid in new int?[] { null, -1, 101 })
        {
            guest.ApplyLobbyState(message with { AutomaticMarks = null, AiTankReductionPercent = invalid });
            Assert.That(guest.AutomaticMarks, Is.True);
            Assert.That(guest.AiBonuses?.tankReductionPercent, Is.EqualTo(10));
            Assert.That(guest.AiBonuses?.healingPercent, Is.Zero);
        }
    }

    [Test]
    public void OlderDesktopSaveKeepsTheCurrentTankReduction()
    {
        var settings = new AiBonusSettings { damagePercent = 2, healingPercent = 15 };
        Assert.That(settings.IsValid(), Is.True);
        Assert.That(settings.tankReductionPercent, Is.Null);
        Assert.That(new AiBonusSettings { damagePercent = 2, healingPercent = 15, tankReductionPercent = 101 }.IsValid(), Is.False);
    }
}
