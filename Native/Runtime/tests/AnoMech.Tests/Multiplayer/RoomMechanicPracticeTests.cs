using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using static AnoMech.Scenarios.Dragonsong.DragonsongConstants;
using FruActions = AnoMech.Scenarios.Fru.FruConstants;
using NUnit.Framework;

namespace AnoMech.Tests;

public sealed class RoomMechanicPracticeTests
{
    [Test]
    public void ListedRoomDutiesKeepExistingWireIdsAndAddMechanicPractices()
    {
        Assert.That(ProjectRoomDuty.All[0].Id, Is.EqualTo("dragonsong.combat90"));
        Assert.That(ProjectRoomDuty.FromWire(0x10003)!.Id, Is.EqualTo("dragonsong.combat90"));
        Assert.That(ProjectRoomDuty.FromWire(0x10021)!.Id, Is.EqualTo("fru.full"));
        Assert.That(ProjectRoomDuty.FromWire(0x10000)!.Id, Is.EqualTo("dragonsong.full"));
        Assert.That(ProjectRoomDuty.All.Select(duty => duty.WireId), Is.Unique);
        Assert.That(ProjectRoomDuty.ListedDuties.Select(duty => duty.Id), Does.Contain("dragonsong.mech.strength").And.Contain("fru.mech.apocalypse"));
        Assert.That(ProjectRoomDuty.ListedDuties.Single(duty => duty.Id == "dragonsong.mech.akh").Create(), Is.TypeOf<RoomDragonsongMechanicPractice>());
        Assert.That(((RoomFruMechanicPractice)ProjectRoomDuty.ListedDuties.Single(duty => duty.Id == "fru.mech.darklit").Create()).Inner,
            Is.TypeOf<AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongScenario>());
    }

    [Test]
    public void HostAndPeerStartDragonsongMechanicPracticeAndStayOnThatBlock()
    {
        using var scope = new TestClient.RoomScope();
        var hostSeat = new PlayerSeat(PartyRole.MeleeDpsA, false);
        var guest = new PlayerSeat(PartyRole.CasterDps, false);
        var room = new MultiplayerRun(633, hostSeat, [guest], TestRelay.Perfect, TestRelay.Perfect, manualPulls: true);
        var host = room.Host;
        var peer = room.Peers.Single();
        room.Lobby(hostSeat, [guest]);
        host.Do(() => host.Game.GodMode = true);
        var duty = ProjectRoomDuty.ListedDuties.Single(entry => entry.Id == "dragonsong.mech.sanctity");
        host.Do(() => host.Multiplayer.SelectRoomScenario(duty.Id));
        room.RunUntil(() => peer.Multiplayer.Session.ScenarioIndex == duty.WireId && peer.Multiplayer.OwnAiConfirmed, 5, "duty");
        Assert.That(peer.Multiplayer.Session.ToMessage().ScenarioIndex, Is.EqualTo(duty.WireId));
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(duty), 0, 0, 633, null)));
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 12, "party seated");
        host.Do(() => Assert.That(host.Multiplayer.BeginCountdown(), Is.True));
        room.RunUntil(() => host.Game.ActiveScenario != null && peer.Game.ActiveScenario != null, 20, "pull");
        Assert.That(host.Game.ActiveScenario, Is.TypeOf<RoomDragonsongMechanicPractice>());
        Assert.That(peer.Game.ActiveScenario, Is.TypeOf<RoomDragonsongMechanicPractice>());
        room.RunUntil(() => host.Game.World.Children.OfType<SimEnemy>().Any(enemy => enemy.BNpcBaseId == BNpcBaseId.KingThordan && enemy.CastActionId == ActionId.SanctityOfTheWard), 8, "sanctity cast");
        room.RunUntil(() => host.Game.Events.Elapsed >= 20f, 30, "mechanic window");
        Assert.That(((RoomDragonsongMechanicPractice)host.Game.ActiveScenario!).Phase, Is.SameAs(DragonsongZone.Thordan));
        Assert.That(host.Game.World.Children.OfType<SimEnemy>().Any(enemy => enemy.BNpcBaseId == BNpcBaseId.Nidhogg && enemy.IsActive), Is.False);
        Assert.That(peer.Game.ActiveScenario, Is.TypeOf<RoomDragonsongMechanicPractice>());
    }

    [Test]
    public void HostAndPeerStartEdenMechanicPractice()
    {
        using var scope = new TestClient.RoomScope();
        var hostSeat = new PlayerSeat(PartyRole.MainTank, false);
        var guest = new PlayerSeat(PartyRole.CasterDps, false);
        var room = new MultiplayerRun(1079, hostSeat, [guest], TestRelay.Perfect, TestRelay.Perfect, manualPulls: true);
        var host = room.Host;
        var peer = room.Peers.Single();
        foreach (var client in new[] { host, peer })
            client.Fake.BattleCharas.Player.Level = 100;
        room.Lobby(hostSeat, [guest]);
        host.Do(() => host.Game.GodMode = true);
        var duty = ProjectRoomDuty.ListedDuties.Single(entry => entry.Id == "fru.mech.apocalypse");
        host.Do(() => host.Multiplayer.SelectRoomScenario(duty.Id));
        room.RunUntil(() => peer.Multiplayer.Session.ScenarioIndex == duty.WireId && peer.Multiplayer.OwnAiConfirmed, 5, "duty");
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(duty), 0, 0, 1079, null)));
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 12, "party seated");
        host.Do(() => Assert.That(host.Multiplayer.BeginCountdown(), Is.True));
        room.RunUntil(() => host.Game.ActiveScenario != null && peer.Game.ActiveScenario != null, 20, "pull");
        Assert.That(((RoomFruMechanicPractice)host.Game.ActiveScenario!).Inner, Is.TypeOf<FruP3ApocalypseScenario>());
        Assert.That(((RoomFruMechanicPractice)peer.Game.ActiveScenario!).Inner, Is.TypeOf<FruP3ApocalypseScenario>());
        room.RunUntil(() => host.Game.World.Children.OfType<SimEnemy>().Any(enemy => enemy.CastActionId == FruActions.ActionId.SpellInWaitingRefrain), 8, "apocalypse cast");
        Assert.That(peer.Game.ActiveScenario, Is.TypeOf<RoomFruMechanicPractice>());
    }
}
