using System;
using System.Collections.Generic;

namespace AnoMech.Core.Combat;

public sealed partial class OwnedWorldCombatTransport
{
    private readonly HashSet<ushort> practiceBarriers = [];

    internal bool RegisterPracticeBarrier(CombatActorToken owner, ushort status, uint amount, float seconds)
    {
        if (!UsesLevel100Rules || !ShieldReady(out _) || amount == 0 || seconds <= 0 ||
            !TryRead(owner, out var actor, out _) || actor is not { Alive: true, LocalPlayer: true } ||
            !Census(owner, shieldOwners.GetValueOrDefault(owner), out _)) return false;
        practiceBarriers.Add(status);
        return RegisterPartyShield(owner, [owner], status, amount, world.Events.Elapsed + seconds,
            Guid.NewGuid(), "Solo practice ability", replaceGalvanize: true);
    }

    internal void TickPracticeBarriers()
    {
        if (practiceBarriers.Count == 0) return;
        if (shieldOwners.Count == 0) { practiceBarriers.Clear(); return; }
        ShieldReady(out _);
    }
}
