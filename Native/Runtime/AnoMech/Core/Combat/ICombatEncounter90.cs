using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Combat;

// A suggested input during a mechanic. The job model and live client still
// validate availability, range, movement and release. Ground is scenario-local.
internal readonly record struct EncounterSupport90(uint Action, Vector3? Ground = null, bool WeaveOnly = false,
    SimCharacter? Recipient = null, (IncomingHit Hit, float ImpactIn)? BarrierFor = null);
internal readonly record struct EncounterHealthCap90(ushort StatusId, byte RetainedPercent);

// A local opening may opt into the shared job runtime without inheriting Dragonsong's
// targets, encounter actions, food, checkpoint resources or support schedule.
internal interface ICombatEncounter90
{
    CombatJobSync Sync { get; }
    bool CombatComplete => false;
    bool HoldsOffense(SimCharacter source) => false;
    CombatEquipment90 Equipment(uint job, IReadOnlyList<uint> party);
    IReadOnlyList<SimEnemy> TargetsFor(SimCharacter source);

    IReadOnlyList<SimEnemy> AreaTargetsFor(SimCharacter source) => TargetsFor(source);

    float TargetWindowRemaining(SimEnemy target) => float.MaxValue;
    float UntargetableDurationAfterWindow(SimEnemy target) => 0;

    bool HasSuccessor(SimEnemy target) => false;

    float? TargetReturnsIn => null;
    float? SecondTargetIn(SimCharacter source) => null;
    float PreferAreaFor(SimCharacter source) => 0;
    float? NextBurstIn => null;

    float NextImmediateMoveIn(SimCharacter source) => float.MaxValue;

    bool HoldsPosition(SimCharacter source) => false;
    bool HoldsPosition(SimCharacter source, SimEnemy target) => HoldsPosition(source);

    bool HoldsFacing(SimCharacter source, float releaseIn) => false;

    IEnumerable<EncounterSupport90> SupportFor(SimCharacter source) => [];
    void ConfirmSupport(SimCharacter source, uint action) { }
    bool DeferAreaRecovery(SimCharacter source, uint action, float deadline) => false;
    EncounterHealthCap90? HealthCapOnHit(uint action) => null;
    bool RecoveryCanWait(SimCharacter member) => false;
    bool ReserveHealingResource(SimCharacter source) => false;
    int ReservedHealingCharges(SimCharacter source) =>
        ReserveHealingResource(source) ? source.Proxy?.ClassJob == 24 ? 3 : 1 : 0;
    (SimEnemy Owner, uint Action, float In)? AssignedHit(SimCharacter member) => null;
    uint ForecastRaidwide(uint cast) => 0;

    uint? AssignedAbility(SimCharacter source, SimEnemy target) => null;
    void ConfirmAbility(SimCharacter source, SimEnemy target, uint action, uint global) { }

    SimEnemy? PreferredTarget(SimCharacter source) =>
        !HoldsOffense(source) && TargetsFor(source) is [var first, ..] ? first : null;

    CombatDamageAdmissionDecision QuoteDamage(SimCharacter source, SimCharacter target)
    {
        foreach (var enemy in TargetsFor(source))
            if (ReferenceEquals(enemy, target))
                return new(CombatDamageAdmissionState.Allowed, "Active encounter target.",
                    "encounter90", enemy, enemy.TargetabilityRevision);
        return new(CombatDamageAdmissionState.Denied, "Target is outside this actor's attack window.", "encounter90");
    }
}
