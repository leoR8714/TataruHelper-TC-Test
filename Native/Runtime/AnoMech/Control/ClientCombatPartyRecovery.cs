using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Combat;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dragonsong;
using AnoMech.Scenarios.Dragonsong.P45Rescue;
using AnoMech.Scenarios.Dsr;

namespace AnoMech.Control;

public sealed partial class ClientCombatRuntime
{
    private enum RecoveryReason { IncomingHit, Transition, Injury }

    private IEnumerable<(CombatJobModelAction Action, SimCharacter Target)> RecoveryActions(
        SimCharacter source, CombatJobModelBridge model, CombatPartyRecovery.Risk[] patients, RecoveryReason reason,
        bool reserveBenediction, Func<uint, CombatJobActionMetadata?> metadata)
    {
        if (patients.Length == 0 || source.Proxy is not { } actor) yield break;
        var job = actor.ClassJob;
        var encounter = LocalEncounter90;
        var now = game.World.Events.Elapsed;
        CombatJobModelAction? Ready(uint id, float deadline) => model.Actions(id).FirstOrDefault(a =>
            a.ActionId == id && CombatPartyRecovery.Fits(a, source, now, deadline) &&
            (a.CastSeconds == 0 || CombatCastMovement.CanWalkDuringCast(source) ||
                encounter == null || encounter.NextImmediateMoveIn(source) >= a.CastSeconds));
        var first = patients[0];
        if (reason == RecoveryReason.Injury && encounter != null && job == 24 && !reserveBenediction &&
            metadata(140) is { } emergency && Ready(140, first.In) is { AbsoluteHealing: true } benediction)
            foreach (var patient in patients)
                if (CombatPartyRecovery.Critical(patient.Target) && !HasReleasedHeal(patient.Target, 140) &&
                    CombatPartyRecovery.Reaches(source, patient.Target, emergency))
                    yield return (benediction, patient.Target);
        if (first.Target is not SimEnemy && patients.Count(p => p.Target is not SimEnemy) >= (reason == RecoveryReason.Injury ? 3 : 2))
        {
            foreach (var id in CombatPartyRecovery.Area(job, model.BaseNumericProfile.Level))
            {
                if (encounter?.DeferAreaRecovery(source, id, first.In) == true ||
                    metadata(id) is not { CanTargetSelf: true, EffectRange: > 0 } row ||
                    Vector3.Distance(source.Position, first.Target.Position) > row.EffectRange ||
                    patients.Count(p => p.Target is not SimEnemy && Vector3.Distance(source.Position, p.Target.Position) <= row.EffectRange) < 2 ||
                    Ready(id, first.In) is not { } action) continue;
                yield return (action, source);
            }
        }
        foreach (var patient in patients)
        {
            if (HasReleasedHeal(patient.Target, 140)) continue;
            if (patient.In > 3 && patient.Target.Health > .45m * patient.Target.MaxHealth &&
                (HasDirectHealPlanned(source, patient.Target) || HasReleasedHeal(patient.Target))) continue;
            foreach (var id in CombatPartyRecovery.Direct(job))
            {
                if (id == 189 && HoldEncounterLustrate(source, model, patient.In) &&
                        (reason != RecoveryReason.Injury || patient.Target.Health > .30m * patient.Target.MaxHealth) ||
                    id == 16531 && HoldLastGroupLily(source, model, patient.In) ||
                    metadata(id) is not { } row || !CombatPartyRecovery.Reaches(source, patient.Target, row) ||
                    Ready(id, patient.In) is not { } action ||
                    reason == RecoveryReason.Injury && CombatPartyRecovery.Priority == 0 && DeferScholarSpell(source, patient.Target, id)) continue;
                yield return (action, patient.Target);
            }
            if (reason == RecoveryReason.IncomingHit && job == 24 && !reserveBenediction && patient.In > .62f &&
                (patient.In <= 1.25f || !HasReleasedHeal(patient.Target)) && metadata(140) is { } bene &&
                CombatPartyRecovery.Reaches(source, patient.Target, bene) && Ready(140, patient.In) is { AbsoluteHealing: true } instant)
                yield return (instant, patient.Target);
        }
    }

    private bool TryPreparePartyRecovery(SimPartyNpc source, CombatJobModelBridge model,
        DragonsongFight? fight, out DsrNpcSupportPlan? support)
    {
        support = null;
        var world = game.World;
        CombatJobActionMetadata? Metadata(uint id) => NpcModelActionMetadata(source, id);
        var rescue = fight?.ActiveRescue?.ForecastRescue();
        if (rescue is { } forecast)
            foreach (var action in RescueActions(source, model, forecast, Metadata))
                if (BuildModelPlan(source, forecast.Ally, model, action, true, out var rescuePlan, rescueDeficit: true))
                {
                    support = ModelSupport(rescuePlan!);
                    return true;
                }
        var patients = fight != null
            ? PartyRecovery.Forecast(world, transport!, Scenarios.Dragonsong.DragonsongFight.ForecastRaidwide)
                .Select(r => new CombatPartyRecovery.Risk(r.Target, r.In, r.Deficit)).ToArray()
            : LocalEncounter90 is { } encounter
                ? CombatPartyRecovery.Forecast(world, transport!, encounter.ForecastRaidwide, encounter) : [];
        var reason = RecoveryReason.IncomingHit;
        if (patients.Length == 0)
        {
            if (fight?.NeedsTransitionRecovery(world) == true)
            {
                reason = RecoveryReason.Transition;
                patients = world.Party.ActiveMembers().Where(m => m.Health > 0 && m.Health < m.MaxHealth && !HasPendingHeal(source, m))
                    .OrderBy(m => (double)m.Health / m.MaxHealth)
                    .Select(m => new CombatPartyRecovery.Risk(m, float.PositiveInfinity, 0)).ToArray();
            }
            else if (LocalEncounter90 is { } local && CombatPartyRecovery.Priority == 0)
            {
                reason = RecoveryReason.Injury;
                patients = world.Party.ActiveMembers().Where(m => CombatPartyRecovery.Critical(m) && !local.RecoveryCanWait(m) &&
                        !DirectHealArriving(m, local))
                    .OrderBy(m => HasDirectHealPlanned(source, m))
                    .ThenBy(m => CombatPartyRecovery.EffectiveRatio(m))
                    .Select(m => new CombatPartyRecovery.Risk(m, float.PositiveInfinity, 0)).ToArray();
            }
            else if (fight?.SourceOwnsActions == true || LocalEncounter90 != null)
            {
                if (source.ClassJob is 24 or 28 &&
                    fight is { HasFinalRaidPlan90: true } or { Phase: "P6", SourceOwnsP6Healing: true }) return false;
                reason = RecoveryReason.Injury;
                patients = CombatPartyRecovery.Injuries(world, CombatPartyRecovery.Priority, patient =>
                    LocalEncounter90?.RecoveryCanWait(patient) == true || HasReleasedHeal(patient, 140) ||
                    !CombatPartyRecovery.Critical(patient) && HasPendingHeal(source, patient));
            }
            else return false;
        }
        foreach (var (action, target) in RecoveryActions(source, model, patients, reason, rescue?.ReserveBenediction == true, Metadata))
            if (BuildModelPlan(source, target, model, action, true, out var plan, observedGroupRecovery: true, rescueDeficit: true))
            {
                support = ModelSupport(plan!);
                return true;
            }
        return fight != null && TryPreparePartyRecoveryDsr(source, model, fight, out support);
    }

    private IEnumerable<CombatJobModelAction> RescueActions(SimCharacter healer, CombatJobModelBridge model,
        DragonsongP45RescueScenario.RescueForecast rescue, Func<uint, CombatJobActionMetadata?> metadata)
    {
        if (healer.Proxy is not { } actor || HasReleasedHeal(rescue.Ally, 140)) yield break;
        var job = actor.ClassJob;
        var now = game.World.Events.Elapsed;
        var deadline = rescue.PureIn;
        var early = job == 24 && rescue.Exposed && deadline <= 16 &&
            Scenarios.Dragonsong.DragonsongFight.SecondsToSourceCooldown(model, "cd_BENEDICTION") is > 0 and var cd &&
            cd + .62 >= deadline && !game.World.Party.ActiveMembers().Any(m => m.Health <= .3m * m.MaxHealth);
        if (!rescue.Emergency && !early) yield break;
        if (job == 24 && rescue.Emergency && metadata(140) is { } bene && CombatPartyRecovery.Reaches(healer, rescue.Ally, bene) &&
            model.Actions(140).FirstOrDefault(a => a.Ready && a.AbsoluteHealing) is { } instant)
            yield return instant;
        if (!rescue.Critical && HasPendingHeal(healer, rescue.Ally)) yield break;
        foreach (var id in CombatPartyRecovery.Direct(job))
        {
            if (metadata(id) is not { } row || !CombatPartyRecovery.Reaches(healer, rescue.Ally, row)) continue;
            if (model.Actions(id).FirstOrDefault(a => a.ActionId == id && CombatPartyRecovery.Fits(a, healer, now, deadline)) is { } heal)
                yield return heal;
        }
    }

    private bool TryPreparePartyRecoveryDsr(SimPartyNpc source, CombatJobModelBridge model,
        DragonsongFight fight, out DsrNpcSupportPlan? support)
    {
        support = null;
        var world = game.World;
        var now = world.Events.Elapsed;
        var risks = PartyRecovery.Forecast(world, transport!, Scenarios.Dragonsong.DragonsongFight.ForecastRaidwide);
        var transition = risks.Length == 0 && fight.NeedsTransitionRecovery(world);
        if (!transition && risks.Length == 0) return false;
        bool Covered(SimCharacter member) => modelPlans.Values.Any(p => p.Source != source && p.Healing &&
            activeModelPlans.Contains(p.Source) && p.Source.IsAlive() && p.Target == member &&
            PartyRecovery.Direct(p.Source.ClassJob).Contains(p.Action.ActionId));
        var patients = transition
            ? world.Party.ActiveMembers().Where(m => m.Health > 0 && m.Health < m.MaxHealth)
                .OrderBy(m => (double)m.Health / m.MaxHealth).Select(m => new PartyRecovery.Risk(m, float.PositiveInfinity, 0)).ToArray()
            : risks;
        if (patients.Length == 0) return false;
        if (patients.Length >= 2)
        {
            foreach (var id in PartyRecovery.Area(source.ClassJob, 90))
            {
                if (NpcModelActionMetadata(source, id) is not { EffectRange: > 0 } row ||
                    Vector3.Distance(source.Position, patients[0].Target.Position) > row.EffectRange ||
                    patients.Count(p => Vector3.Distance(source.Position, p.Target.Position) <= row.EffectRange) < 2 ||
                    model.Actions(id).FirstOrDefault(a => a.ActionId == id && PartyRecovery.Fits(a, source, now, patients[0].In)) is not { } action ||
                    !BuildModelPlan(source, source, model, action, true, out var area, observedGroupRecovery: true)) continue;
                support = ModelSupport(area!);
                return true;
            }
        }
        foreach (var patient in patients.OrderBy(p => Covered(p.Target)))
        {
            if (transition && Covered(patient.Target)) continue;
            foreach (var id in PartyRecovery.Direct(source.ClassJob))
            {
                if (NpcModelActionMetadata(source, id) is not { } row || !PartyRecovery.Reaches(source, patient.Target, row) ||
                    model.Actions(id).FirstOrDefault(a => a.ActionId == id && PartyRecovery.Fits(a, source, now, patient.In)) is not { } action ||
                    !BuildModelPlan(source, patient.Target, model, action, true, out var single, rescueDeficit: true)) continue;
                support = ModelSupport(single!);
                return true;
            }
            if (!transition && TryPrepareEmergencyBenediction(source, model, patient.Target, patient.In, out support)) return true;
        }
        return false;
    }
}
