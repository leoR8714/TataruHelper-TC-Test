using System;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    private long nextSceneAt;
    private readonly System.Collections.Generic.Dictionary<Guid, long> waitingForCombat = [];

    private bool CurrentLanReporter(PartyRole role, Guid pull, long life) =>
        running && pull != Guid.Empty && pull == Session.PullId &&
        Plugin.Game.World.Party.Get(role) is { } actor && actor.IsAlive() && actor.LifeRevision == life;

    private void PublishLanScene(bool opening)
    {
        if (recorder is not { Recording: true } source || Session.PullId == Guid.Empty) return;
        nextSceneAt = NowMs + 2000;
        FlushPackets(force: true);
        var world = Plugin.Game.World;
        if (source.CaptureScene(world, opening, includeOpeningSeats: opening && pendingEntered == null &&
            Plugin.Game.Opening is { Ready: true } prepared && ReferenceEquals(prepared.Parameters, hostRunParams)) is { } scene)
            _ = Send(new GamePacketsMessage([scene]) { Pull = Session.PullId, HostTime = world.Events.Elapsed });
    }

    private void BindReadyRoomSeats()
    {
        if (!IsLan || !Plugin.Game.World.Party.TakeReadyRoomBindings(Session.PullId)) return;
        if (IsHost)
        {
            recorder?.TagSeats(Plugin.Game.World.Party, Session.ClaimedBy);
            TagBotSeats();
        }
        else
        {
            peerNatives?.TagSeats(Plugin.Game.World.Party, RemoteSeats());
            TagBotSeats();
        }
    }

    private void ConfirmLanEntry()
    {
        if (!waitingForLanScene || !IsLan || !peerEnteredInstance || peerRunStarted ||
            replay?.OpeningArrived != true || !Plugin.Game.World.Party.RoomSeatsPresent) return;
        waitingForLanScene = false;
        _ = Send(new EnteredMessage(MyPeerId, Session.PullId));
    }

    // Signs are optional on TC; keep a no-op so LAN tick can still call it.
    private void ObserveRoomSigns() { }
}
