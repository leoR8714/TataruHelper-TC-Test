using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Combat;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using Moniqi.Control.Protocol;

namespace AnoMech.Control;

public sealed partial class ClientCombatRuntime
{
    private ICombatEncounter90? LocalEncounter90
    {
        get
        {
            if (game.ActiveScenario is not ICombatEncounter90 encounter || !encounter.Sync.IsSynchronized())
                return null;
            if (game.Mode != SessionMode.Local) return null;
            return encounter;
        }
    }

    private bool SharedPlayerRun => PlayerDragonsong || SelectedTrainingRun || LocalEncounter90 != null;
    private readonly Dictionary<uint, CombatEquipment90> encounterGear = [];
    private readonly Dictionary<CombatJobModelBridge, CombatScholarFairy> encounterFairies = [];
    private uint[]? encounterRoster;

    private void TickEncounterFairies(float now)
    {
        var encounter = LocalEncounter90;
        if (encounter == null || transport is not { Ready: true } owner || !owner.JobSync.IsSynchronized() ||
            owner.UsesLevel100Rules || encounter.CombatComplete) return;
        if (playerModelJob == 28 && playerModelActor != null && playerModel != null && playerModelFailure == null)
            Tick(playerModelActor, playerModel, "player");
        foreach (var (actor, model) in liveJobModels)
            if (actor.ClassJob == 28)
                Tick(actor, model, $"npc:{actor.Role}");

        void Tick(SimCharacter actor, CombatJobModelBridge model, string stream)
        {
            if (!encounterFairies.TryGetValue(model, out var fairy))
            {
                fairy = new(game.World, owner,
                    () => transport == owner && owner.Ready && SharedPlayerRun && LocalEncounter90 == encounter &&
                        encounter?.CombatComplete != true && encounterFairies.ContainsKey(model) && !model.Faulted &&
                        (actor is SimPartyNpc npc ? liveJobModels.GetValueOrDefault(npc) == model :
                            playerModel == model && playerModelActor == actor && playerModelFailure == null),
                    (_, action, reason) => Core.DiagnosticLog.Warn($"[Combat] Scholar fairy action {action}: {reason}"),
                    Retain, $"{stream}.scholar.fairy.healing");
                encounterFairies.Add(model, fairy);
            }
            fairy.TickScholarFairy(now, actor, model);
        }
    }

    internal static SimEnemy? EncounterAutoTarget(ICombatEncounter90 encounter, SimCharacter actor, ulong? selected)
    {
        if (selected != null)
        {
            if (encounter.HoldsOffense(actor)) return null;
            foreach (var enemy in encounter.TargetsFor(actor))
                if (enemy.GameObjectId.Id == selected && CombatAttackTarget.Available(enemy)) return enemy;
        }
        return encounter.PreferredTarget(actor);
    }

    private CombatEquipment90? EquipmentFor(uint job)
    {
        if (LocalEncounter90 is not { } encounter) return null;
        if (encounterGear.TryGetValue(job, out var prepared)) return prepared;
        if (encounterRoster == null)
        {
            var jobs = game.World.Party.AllMembers().Select(member => member switch
            {
                SimPartyNpc npc => (uint)npc.ClassJob,
                SimNetworkPuppet puppet => puppet.ClassJob,
                SimPlayer { Proxy: { Exists: true } actor } => actor.ClassJob,
                _ => 0u
            }).ToArray();
            var partySize = game.ActiveScenario is Scenarios.Training.Training80Scenario ? 1 : 8;
            if (jobs.Length != partySize || jobs.Any(id => CombatJobCatalog.Find(id) == null)) return null;
            encounterRoster = jobs;
        }
        var gear = encounter.Equipment(job, encounterRoster);
        if (gear.Sync != encounter.Sync || gear.Attributes.JobId != job)
            throw new InvalidOperationException("The party equipment does not match the selected encounter.");
        encounterGear.Add(job, gear);
        return gear;
    }

    private CombatEquipment90? PlayerEquipment90()
    {
        if (game.Player?.Proxy is not { Exists: true } actor ||
            EquipmentFor(actor.ClassJob) is not { } gear || actor.Level != gear.Practice.Level) return null;
        return gear;
    }

    private void ClearEncounterBindings()
    {
        encounterGear.Clear();
        encounterRoster = null;
        encounterFairies.Clear();
        encounterPending.Clear();
    }

    private void ConfirmEncounterAbility(SimCharacter source, SimCharacter target, CombatJobModelBridge model,
        string sequence, uint action)
    {
        if (game.Opening != null) return;
        if (LocalEncounter90 is not { } encounter) return;
        ObserveReleasedHeal(source, action, model, sequence);
        if (target is not SimEnemy enemy)
            encounter.ConfirmSupport(source, action);
        else if (model.TryGetConfirmedStatusSequence(sequence, out var global))
            encounter.ConfirmAbility(source, enemy, action, global);
    }

    private void CaptureEncounter90(CombatSnapshot snapshot, CombatJobSync sync, bool preparing)
    {
        var gear = preparing ? PlayerEquipment90() : PlayerEquipment90();
        var attributes = gear?.Attributes;
        var numeric = attributes?.Numeric;
        var active = !preparing && gear != null && OwnsDsrPlayerModel && playerModel is { Faulted: false } &&
            playerModelFailure == null && transport?.JobSync == gear.Sync;
        snapshot.state = active ? "active" : preparing && gear != null ? "reference" : "unavailable";
        snapshot.profileScope = $"{sync.Equipment().Level} 級／裝等同步 {sync.Equipment().ItemLevel} 練習配裝";
        snapshot.reason = active || preparing && gear != null ? $"模擬隊伍加成 {attributes!.PartyBonusPercent}%，無食物，臨時药效按釋放時結算。"
            : playerModelFailure ?? "等待確認練習配裝和完整隊伍。";
        snapshot.numericProfile = numeric?.Source ?? "";
        snapshot.level = numeric?.Level ?? 0;
        snapshot.weaponDamage = numeric?.WeaponDamage ?? 0;
        snapshot.mainStat = numeric?.MainStat ?? 0;
        snapshot.criticalHit = attributes?.HitAttributes.CriticalHit ?? 0;
        snapshot.directHit = attributes?.HitAttributes.DirectHit ?? 0;
        snapshot.determination = numeric?.Determination ?? 0;
        snapshot.tenacity = numeric?.Tenacity ?? 0;
        snapshot.skillSpeed = attributes?.HitAttributes.SkillSpeed ?? 0;
        snapshot.spellSpeed = attributes?.HitAttributes.SpellSpeed ?? 0;
    }
}
