using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Combat;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dsr;

namespace AnoMech.Control;

public sealed partial class ClientCombatRuntime
{
    private readonly Dictionary<SimPartyNpc, EncounterPending> encounterPending = [];
    private int encounterCursor;

    private sealed record EncounterPending(Guid Id, SimCharacter Target, NpcCombatPreset Preset, DsrNpcCastPlan Plan, bool Support);

    private void TickEncounterParty(bool ordinaryDecisions)
    {
        if (LocalEncounter90 is not { } encounter || encounter.CombatComplete) return;
        var world = game.World;
        var now = world.Events.Elapsed;
        foreach (var (bot, pending) in encounterPending.ToArray())
        {
            if (bot.IsAlive() && !bot.Dead && pending.Target.IsActive &&
                (pending.Target is not SimEnemy enemy || CombatAttackTarget.Available(enemy))) continue;
            CancelPrepared(bot, pending.Plan);
            encounterPending.Remove(bot);
        }
        if (!ordinaryDecisions) return;
        var members = world.Party.AllMembers().OfType<SimPartyNpc>().ToArray();
        if (members.Length == 0) return;
        var started = 0;
        for (var n = 0; n < members.Length && started < 1; n++)
        {
            var source = members[(encounterCursor + n) % members.Length];
            if (!world.Party.IsBotDriven(source) || !source.AiEnabled || source.Dead || source.ActionsLocked ||
                source.Casting.IsBusy || world.Party.IsUsingLimitBreak(source) || encounterPending.ContainsKey(source))
                continue;
            if (!NpcCombatPresets.TryGet(source.ClassJob, out var preset) || preset == null) continue;
            encounterCursor = (encounterCursor + n + 1) % members.Length;
            if (TryPrepareSupport(world, source, preset, out var support) && support != null)
            {
                if (BeginEncounterCast(source, support.Target, preset, support.Cast, true)) started++;
                continue;
            }
            var boss = encounter.PreferredTarget(source);
            if (boss == null || world.Party.AutoStop.HeldBoss(world) == boss) continue;
            if (!TryPrepare(world, source, boss, preset, out var plan) || plan == null) continue;
            var target = plan.PreparedTarget ?? boss;
            if (BeginEncounterCast(source, target, preset, plan, target is not SimEnemy)) started++;
        }
    }

    private bool BeginEncounterCast(SimPartyNpc source, SimCharacter target, NpcCombatPreset preset,
        DsrNpcCastPlan plan, bool support)
    {
        var world = game.World;
        if (!target.IsActive || target.Dead || target is SimEnemy { Targetable: false } ||
            !float.IsFinite(plan.CastSeconds) || plan.CastSeconds < 0 ||
            !float.IsFinite(plan.RecastSeconds) || plan.RecastSeconds <= 0 ||
            !float.IsFinite(plan.Range) || plan.Range < 0 ||
            !CombatAttackTarget.InRange(source, target, plan.Range) ||
            plan.CastSeconds > 0 && !CombatCastMovement.CanWalkDuringCast(source) &&
                (source.MoveDestination != null || source.IsForcedMoving) ||
            source.Proxy is not { } proxy || proxy.Mana < plan.ManaCost ||
            !BeginPrepared(world, source, preset, plan))
        {
            CancelPrepared(source, plan);
            return false;
        }
        var pending = new EncounterPending(Guid.NewGuid(), target, preset, plan, support);
        encounterPending[source] = pending;
        try
        {
            world.Party.Act(source, new EnemyAction(plan.ActionId != 0 ? plan.ActionId : preset.Action.ActionId)
            {
                Cast = new() { CastSecondsOverride = plan.CastSeconds == 0 && plan.SourceOwnedAbility ? null : plan.CastSeconds },
                AllowCasterWalk = true,
                OnCastMoved = () =>
                {
                    if (encounterPending.TryGetValue(source, out var active) && ReferenceEquals(active, pending))
                    {
                        CancelPrepared(source, plan);
                        encounterPending.Remove(source);
                    }
                },
                PrepareExternalResponse = ctx => ctx.RegisterExternalResponse(() => ReleaseEncounterCast(source, pending)),
            }, target);
        }
        catch
        {
            CancelPrepared(source, plan);
            encounterPending.Remove(source);
            throw;
        }
        return true;
    }

    private EnemyActionResponseDisposition ReleaseEncounterCast(SimPartyNpc source, EncounterPending pending)
    {
        if (!encounterPending.TryGetValue(source, out var current) || !ReferenceEquals(current, pending))
            return EnemyActionResponseDisposition.Fallback;
        encounterPending.Remove(source);
        var ok = pending.Support
            ? ResolveSupportPrepared(game.World, source, pending.Target, pending.Preset, pending.Id, pending.Plan)
            : pending.Target is SimEnemy enemy &&
              ResolvePrepared(game.World, source, enemy, pending.Preset, pending.Id, pending.Plan);
        return ok ? EnemyActionResponseDisposition.Owned : EnemyActionResponseDisposition.Fallback;
    }
}
