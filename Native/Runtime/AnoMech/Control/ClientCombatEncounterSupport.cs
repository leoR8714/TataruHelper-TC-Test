using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Combat;
using AnoMech.Core.SimObjects;

namespace AnoMech.Control;

public sealed partial class ClientCombatRuntime
{
    private readonly Dictionary<(SimCharacter Source, uint Action), (CombatJobModelBridge Model, string Sequence, float At)> releasedHeals = [];
    private readonly Dictionary<(SimCharacter Source, SimCharacter Patient), float> scholarRecoveryAt = [];

    private void ObserveReleasedHeal(SimCharacter source, uint action, CombatJobModelBridge model, string sequence)
    {
        if (source.Proxy is not { ClassJob: 24 or 28 or 33 or 40 } actor ||
            action is not (133 or 140) && !CombatPartyRecovery.Direct(actor.ClassJob).Contains(action) &&
            !CombatPartyRecovery.Area(actor.ClassJob, model.BaseNumericProfile.Level).Contains(action)) return;
        releasedHeals[(source, action)] = (model, sequence, game.World.Events.Elapsed);
    }

    private bool HasReleasedHeal(SimCharacter recipient, uint? action = null, bool directOnly = false)
    {
        if (releasedHeals.Count == 0 || transport == null || !transport.TryBind(recipient, out var target)) return false;
        foreach (var (key, release) in releasedHeals)
        {
            if ((action == null || key.Action == action) && game.World.Events.Elapsed - release.At is >= 0 and < 1.25f && key.Source.IsAlive() &&
                (!directOnly || key.Action == 140 || key.Source.Proxy is { } caster && CombatPartyRecovery.Direct(caster.ClassJob).Contains(key.Action)) &&
                release.Model.AwaitingFriendlyApplication(release.Sequence, target!)) return true;
        }
        return false;
    }

    private bool HoldEncounterLustrate(SimCharacter source, CombatJobModelBridge model, float deadline) =>
        deadline > 1.5f && source.Proxy?.ClassJob == 28 && LocalEncounter90 is { } encounter &&
        model.Resource("AETHERFLOW") is > 0 and var remaining && remaining <= encounter.ReservedHealingCharges(source);

    private bool HoldLastGroupLily(SimCharacter source, CombatJobModelBridge model, float deadline) =>
        deadline > 3 && LocalEncounter90 is { } encounter &&
        encounter.DeferAreaRecovery(source, 16534, deadline) && model.Resource("LILLIES") == 1;

    private bool HasDirectHealPlanned(SimCharacter source, SimCharacter recipient) =>
        modelPlans.Values.Any(plan => plan.Source != source && plan.Healing && plan.Target == recipient &&
            activeModelPlans.Contains(plan.Source) && plan.Source.IsAlive() &&
            CombatPartyRecovery.Direct(plan.Source.ClassJob).Contains(plan.Action.ActionId));

    private bool HasPendingHeal(SimCharacter source, SimCharacter recipient)
    {
        if (HasReleasedHeal(recipient) || HasDirectHealPlanned(source, recipient)) return true;
        foreach (var other in game.World.Party.ActiveMembers())
        {
            if (other == source || other.Proxy is not { Exists: true, IsCasting: true } proxy ||
                other.Casting.ActionId != proxy.CastActionId) continue;
            if (other.Casting.TargetId == recipient.GameObjectId &&
                CombatPartyRecovery.Direct(proxy.ClassJob).Contains(proxy.CastActionId)) return true;
            if (recipient is SimEnemy || recipient.MoveDestination != null || proxy.CastActionId is not (124 or 133 or 186 or 3600 or 24286)) continue;
            var action = other is SimPartyNpc npc ? NpcModelActionMetadata(npc, proxy.CastActionId)
                : ModelActionMetadata(proxy.CastActionId);
            if (action is { EffectRange: > 0 } area &&
                Vector3.Distance(other.Position, recipient.Position) <= area.EffectRange) return true;
        }
        return false;
    }

    private bool DirectHealArriving(SimCharacter patient, ICombatEncounter90 encounter) =>
        HasReleasedHeal(patient, 140) ||
        encounter.AssignedHit(patient) is not { In: <= 3 } && HasReleasedHeal(patient, directOnly: true);

    private bool DeferScholarSpell(SimCharacter source, SimCharacter patient, uint action)
    {
        if (action is not (185 or 190) || LocalEncounter90 is not { } encounter ||
            patient.Health + (long)patient.ConfirmedShieldHp <= .45m * patient.MaxHealth ||
            encounter.AssignedHit(patient) is { In: <= 5 } || encounter.PreferredTarget(source) == null ||
            !game.World.Party.ActiveMembers().Any(m => m != source && m.Proxy?.ClassJob is 24 or 33 or 40 &&
                game.World.Party.IsBotDriven(m) && !m.ActionsLocked && CombatAttackTarget.InRange(m, patient, 30))) return false;
        var now = game.World.Events.Elapsed;
        return scholarRecoveryAt.TryAdd((source, patient), now) || now - scholarRecoveryAt[(source, patient)] < 2.5f;
    }
}
