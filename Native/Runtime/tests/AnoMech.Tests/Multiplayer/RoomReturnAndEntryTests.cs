using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;

namespace AnoMech.Tests;

public sealed class RoomReturnAndEntryTests
{
    [TestCase("dragonsong.p3")]
    [TestCase("dragonsong.p4")]
    [TestCase("dragonsong.p5")]
    public void RoomFailRestagesTheSameOpeningWithoutReturningToTheInn(string id)
    {
        using var scope = new TestClient.RoomScope();
        var room = Open(id, out var host, out var peer, out var entry);
        Pull(room, host, peer);
        var pull = host.Multiplayer.Session.PullId;
        host.Do(() => host.Game.World.Party.WipeAllPlayers(1, "wipe"));
        room.RunUntil(() => host.Multiplayer.Session.PullId != pull && host.Game.Opening?.Ready == true && peer.Game.Opening != null, 12, "wipe reset");
        AssertReturnedToOpening(host, peer, entry, pull);

        Pull(room, host, peer);
        pull = host.Multiplayer.Session.PullId;
        host.Do(() => host.Game.World.Fail("room mechanic failed", freeze: true));
        room.RunUntil(() => host.Multiplayer.Session.PullId != pull && host.Game.Opening?.Ready == true && peer.Game.Opening != null, 12, "fail reset");
        AssertReturnedToOpening(host, peer, entry, pull);
        Assert.That(room.Failure, Is.Null);
    }

    [Test]
    public void GodModeWipeDoesNotReturnAndLeaveStillGoesToTheInn()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out _);
        Pull(room, host, peer);
        var pull = host.Multiplayer.Session.PullId;
        host.Do(() => host.Game.GodMode = true);
        host.Do(() => host.Game.World.Party.WipeAllPlayers(1, "wipe"));
        Advance(room, 6);
        Assert.That(host.Multiplayer.Session.PullId, Is.EqualTo(pull));
        Assert.That(host.Game.ActiveScenario, Is.Not.Null);
        Assert.That(host.Fake.Zone.IsActive, Is.True);
        host.Do(() => host.Game.Leave());
        room.RunUntil(() => !host.Fake.Zone.IsActive && !peer.Fake.Zone.IsActive, 8, "leave");
        Assert.That(host.StreamSent.Select(s => s.Message).OfType<EndMessage>().Last().ReturnedToInn, Is.True);
    }

    [Test]
    public void StartCheckWaitsForASettlingPeerInsteadOfCallingThemDisconnected()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out var entry, start: false);
        peer.Do(() =>
        {
            peer.Fake.Zone.Blocked = "zoning";
            peer.Fake.Zone.Settling = "the zone";
        });
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.IsStartCheckPending, 5, "start check");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Is.Null);
        Advance(room, 2);
        Assert.That(host.Multiplayer.IsStartCheckPending, Is.True, host.Multiplayer.StartCheckFailureReason);
        peer.Do(() =>
        {
            peer.Fake.Zone.Blocked = null;
            peer.Fake.Zone.Settling = null;
        });
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "settled entry");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Is.Null);
        Assert.That(host.Fake.Zone.IsActive && peer.Fake.Zone.IsActive, Is.True);
    }

    [Test]
    public void StartCheckStillAsksAPeerWhoMissedHeartbeatsAndFailsASilentPeer()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p4", out var host, out var peer, out var entry, start: false);
        // Keep both clients framing so NextFrame stays aligned. Delay the peer's uploads until
        // the host marks the peer stale, then restore the link and drain the in-flight queue.
        room.Relay.DelayUploads(1, 9);
        Advance(room, 8.2);
        Assert.That(PeerStale(host, peer), Is.True);
        Assert.That(peer.Multiplayer.IsConnected, Is.True, peer.Multiplayer.SessionEndReason);
        room.Relay.DelayUploads(1, 0);
        // One arrived upload clears stale while later delayed uploads can still occupy the
        // ordered send queue. Drain past the 9s delay before asking for a start-check reply.
        Advance(room, 20);
        Assert.That(PeerStale(host, peer), Is.False);
        Assert.That(peer.Multiplayer.IsConnected, Is.True, peer.Multiplayer.SessionEndReason);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.IsStartCheckPending || host.Game.Opening?.Ready == true, 5, "start check");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Is.Null);
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "late peer answers");
        Assert.That(host.Fake.Zone.IsActive, Is.True);
    }

    [Test]
    public void StartCheckFailsClosedWhenAClaimedPeerStaysSilent()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p4", out var host, out var peer, out var entry, start: false);
        HostOnly(room, host, 9);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        HostOnly(room, host, 6);
        Assert.That(host.Multiplayer.StartCheckFailureReason, Does.Contain("no response"));
        Assert.That(host.Game.Opening, Is.Null);
        Assert.That(peer.Fake.Zone.IsActive, Is.False);
    }

    [Test]
    public void FullPartyEntrySurvivesALoadHitchLongerThanTheStaleTimeout()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p5", out var host, out var peer, out var entry, start: false);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.IsRunning, 12, "host entered");
        HostOnly(room, host, 9);
        Assert.That(host.Multiplayer.IsRunning, Is.True, host.Multiplayer.RunEndReason);
        Assert.That(host.Fake.Zone.IsActive, Is.True);
        Assert.That(PeerStale(host, peer), Is.True);
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "peer finished loading");
        Assert.That(peer.Fake.Zone.IsActive, Is.True);
        Assert.That(host.StreamSent.Select(s => s.Message).OfType<EndMessage>(), Is.Empty);

        Pull(room, host, peer);
        HostOnly(room, host, 9);
        room.RunUntil(() => !host.Multiplayer.IsRunning || !host.Fake.Zone.IsActive, 8, "silent peer mid-fight");
        Assert.That(host.Fake.Zone.IsActive, Is.False);
    }

    [Test]
    public void SilentPeerAfterASlowEntryStillEndsTheStay()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out var entry, start: false);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.IsRunning, 12, "host entered");
        HostOnly(room, host, 9);
        Assert.That(host.Fake.Zone.IsActive, Is.True);
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "peer finished loading");
        HostOnly(room, host, 9);
        room.RunUntil(() => !host.Multiplayer.IsRunning || !host.Fake.Zone.IsActive, 8, "silent after slow entry");
        Assert.That(host.Fake.Zone.IsActive, Is.False);
    }

    [Test]
    public void GuestKeepaliveGoesOutWhenTheHostTickStops()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out _, start: false);
        var before = room.Relay.Sends.Count(s => s.From == 1 && s.Message is RoomKeepaliveMessage);
        PeerOnly(room, peer, 5);
        Assert.That(room.Relay.Sends.Count(s => s.From == 1 && s.Message is RoomKeepaliveMessage), Is.GreaterThan(before));
        Assert.That(peer.Multiplayer.IsConnected, Is.True, peer.Multiplayer.SessionEndReason);
        Assert.That(host.Multiplayer.IsConnected, Is.True);
    }

    [Test]
    public void LoadingGuestWithHeldStartTrafficLeavesAfterTheHostStaysSilent()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out _);
        peer.Do(() => peer.Fake.Framework.HoldPending = true);
        host.Do(() => Assert.That(host.Multiplayer.BeginCountdown(), Is.True));
        room.RunUntil(() => host.Game.ActiveScenario != null && peer.Multiplayer.IsRunning, 20, "host pull");
        Advance(room, 1);
        Assert.That(host.StreamSent.Any(s => s.Message is StartMessage), Is.True);
        // Lobby.Started queues StartRoomScenario. HoldPending keeps that deferred, so Start and
        // later run traffic stay in startHeldMessages instead of StreamTaken.
        Assert.That(peer.Game.ActiveScenario, Is.Null);
        Assert.That(peer.StreamTaken.Any(t => t.Message is StartMessage), Is.False);
        PeerOnly(room, peer, 6);
        Assert.That(peer.Multiplayer.IsConnected, Is.True, peer.Multiplayer.SessionEndReason);
        PeerOnly(room, peer, 4);
        Assert.That(peer.Multiplayer.IsConnected, Is.False);
        Assert.That(peer.Multiplayer.SessionEndReason, Is.Not.Null.And.Not.Empty);
    }

    [Test]
    public void EnteringGuestWaitsThirtySecondsForASilentHost()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p4", out var host, out var peer, out var entry, start: false);
        peer.Do(() => peer.Fake.Framework.HoldPending = true);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => peer.Multiplayer.IsRunning, 12, "peer entering");
        PeerOnly(room, peer, 25);
        Assert.That(peer.Multiplayer.IsConnected, Is.True, peer.Multiplayer.SessionEndReason);
        PeerOnly(room, peer, 7);
        Assert.That(peer.Multiplayer.IsConnected, Is.False);
    }

    [Test]
    public void StuckOpeningRestageEndsTheRunAndLetsTheHostStartAgain()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out var entry);
        Pull(room, host, peer);
        host.Do(() =>
        {
            host.Game.World.Party.WipeAllPlayers(1, "wipe");
            host.Fake.Zone.DelayLoad = true;
        });
        room.RunUntil(() => host.Game.Paused, 8, "wipe pause");
        Advance(room, 14);
        Assert.That(host.Multiplayer.IsRunning, Is.True, host.Multiplayer.RunEndReason);
        Assert.That(host.Fake.Zone.IsActive, Is.True);
        Assert.That(host.Game.ZoneReady, Is.False);
        room.RunUntil(() => !host.Multiplayer.IsRunning, 4, "restage give-up");
        Assert.That(host.Fake.Zone.IsActive && peer.Fake.Zone.IsActive, Is.True);
        Assert.That(host.StreamSent.Select(s => s.Message).OfType<EndMessage>().Last().ReturnedToInn, Is.False);
        Assert.That(host.Multiplayer.RunEndReason, Does.Contain("無法重置到開場"));
        room.RunUntil(() => peer.Multiplayer.RunEndReason != null, 4, "peer sees give-up");
        Assert.That(peer.Multiplayer.RunEndReason, Does.Contain("無法重置到開場"));
        host.Do(() => host.Fake.Zone.DelayLoad = false);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "restart after give-up");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Is.Null);
        Assert.That(host.Fake.Zone.IsActive && peer.Fake.Zone.IsActive, Is.True);
    }

    [Test]
    public void EnteringStaleWarningIsLoggedOnce()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p5", out var host, out var peer, out var entry, start: false);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.IsRunning, 12, "host entered");
        HostOnly(room, host, 9);
        var first = host.Log.Warnings.Count(w => w.Contains("while still entering"));
        HostOnly(room, host, 4);
        var second = host.Log.Warnings.Count(w => w.Contains("while still entering"));
        Assert.That(first, Is.EqualTo(1));
        Assert.That(second, Is.EqualTo(1));
        Assert.That(host.Fake.Zone.IsActive, Is.True);
    }

    [Test]
    public void InnKeepaliveStillBlocksUntilTheBaselineRefreshesAfterAStay()
    {
        using var scope = new TestClient.RoomScope();
        var room = Open("dragonsong.p3", out var host, out var peer, out var entry);
        host.Do(() => host.Game.Leave());
        room.RunUntil(() => !host.Fake.Zone.IsActive && !peer.Fake.Zone.IsActive, 8, "returned to inn");
        host.Do(() => host.Fake.Zone.KeepaliveReady = false);
        peer.Do(() => peer.Fake.Zone.KeepaliveReady = false);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Multiplayer.StartCheckFailureReason != null, 8, "keepalive block");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Does.Contain("等待旅館內正常線上心跳後再進入本地練習。"));
        Assert.That(host.Fake.Zone.IsActive, Is.False);
        host.Do(() => host.Fake.Zone.KeepaliveReady = true);
        peer.Do(() => peer.Fake.Zone.KeepaliveReady = true);
        host.Do(() => host.Multiplayer.StartScenario(new ScenarioSelection(host.Multiplayer.RoomChoice(entry), 0, 0, 633, null)));
        room.RunUntil(() => host.Game.Opening?.Ready == true && peer.Game.Opening != null, 20, "heartbeat refreshed");
        Assert.That(host.Multiplayer.StartCheckFailureReason, Is.Null);
        Assert.That(host.Fake.Zone.IsActive && peer.Fake.Zone.IsActive, Is.True);
    }

    private static MultiplayerRun Open(string id, out TestClient host, out TestClient peer, out ProjectRoomDuty entry, bool start = true)
    {
        var hostSeat = new PlayerSeat(PartyRole.MeleeDpsA, false);
        var guest = new PlayerSeat(PartyRole.ShieldHealer, false);
        var room = new MultiplayerRun(633, hostSeat, [guest], TestRelay.Perfect, TestRelay.Perfect, manualPulls: true);
        host = room.Host;
        peer = room.Peers.Single();
        foreach (var client in new[] { host, peer })
        {
            var captured = client;
            captured.Multiplayer.PrepareCombatJob = (job, ready) => { captured.Fake.BattleCharas.Player.ClassJob = job; ready(null); };
        }
        room.Lobby(hostSeat, [guest]);
        var hostClient = host;
        var peerClient = peer;
        host.Do(() => hostClient.Multiplayer.SelectRoomJob(30));
        peer.Do(() => peerClient.Multiplayer.SelectRoomJob(28));
        var guestId = peer.PeerId;
        room.RunUntil(() => hostClient.Multiplayer.Session.JobOf(guestId) == 28, 5, "seat job");
        entry = ProjectRoomDuty.All.Single(e => e.Id == id);
        var chosen = entry;
        host.Do(() => hostClient.Multiplayer.SelectRoomScenario(id));
        room.RunUntil(() => peerClient.Multiplayer.Session.ScenarioIndex == chosen.WireId && peerClient.Multiplayer.OwnAiConfirmed, 5, "duty");
        if (!start) return room;
        host.Do(() => hostClient.Multiplayer.StartScenario(new ScenarioSelection(hostClient.Multiplayer.RoomChoice(chosen), 0, 0, 633, null)));
        room.RunUntil(() => hostClient.Game.Opening?.Ready == true && peerClient.Game.Opening != null, 12, "party seated");
        return room;
    }

    private static void Pull(MultiplayerRun room, TestClient host, TestClient peer)
    {
        if (host.Game.ActiveScenario != null) return;
        host.Do(() => Assert.That(host.Multiplayer.BeginCountdown(), Is.True));
        room.RunUntil(() => host.Game.ActiveScenario != null && peer.Game.ActiveScenario != null, 20, "pull");
    }

    private static void AssertReturnedToOpening(TestClient host, TestClient peer, ProjectRoomDuty entry, Guid previousPull)
    {
        Assert.That(host.Multiplayer.Session.PullId, Is.Not.EqualTo(previousPull));
        Assert.That(peer.Multiplayer.Session.PullId, Is.EqualTo(host.Multiplayer.Session.PullId));
        Assert.That(host.Fake.Zone.IsActive && peer.Fake.Zone.IsActive, Is.True);
        Assert.That(host.Game.Opening!.Parameters.Scenario.Phase, Is.SameAs(entry.Create().Phase));
        Assert.That(host.Game.ActiveScenario ?? peer.Game.ActiveScenario, Is.Null);
        Assert.That(host.StreamSent.Select(s => s.Message).OfType<EndMessage>().Last().ReturnedToInn, Is.False);
        Assert.That(host.Multiplayer.IsRunning && peer.Multiplayer.IsRunning, Is.True);
    }

    private static bool PeerStale(TestClient host, TestClient peer)
    {
        var stale = false;
        host.Do(() => stale = host.Multiplayer.IsPeerStale(peer.PeerId));
        return stale;
    }

    private static void Advance(MultiplayerRun room, double seconds)
    {
        var end = room.Relay.Now + seconds;
        room.RunUntil(() => room.Relay.Now >= end, seconds + 1, "advance");
    }

    private static void HostOnly(MultiplayerRun room, TestClient host, double seconds)
    {
        var end = room.Relay.Now + seconds;
        while (room.Relay.Now < end)
        {
            room.Relay.AdvanceTo(room.Relay.Now + .05);
            host.Frame(.05f);
        }
    }

    private static void PeerOnly(MultiplayerRun room, TestClient peer, double seconds)
    {
        var end = room.Relay.Now + seconds;
        while (room.Relay.Now < end)
        {
            room.Relay.AdvanceTo(room.Relay.Now + .05);
            peer.Frame(.05f);
        }
    }
}
