using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dragonsong.P2SanctityMeteors;
using AnoMech.Scenarios.Dragonsong.P2SanctityOfTheWard;
using AnoMech.Scenarios.Dragonsong.P2UltimateEnd;
using AnoMech.Scenarios.Dragonsong.P3DiveFromGrace;
using AnoMech.Scenarios.Dragonsong.P5DeathOfTheHeavens;
using AnoMech.Scenarios.Dragonsong.P7DragonKing;

namespace AnoMech.Scenarios.Dragonsong;

internal interface IDragonsongSanctityAi : IScenarioAi<DragonsongP2SanctityOfTheWardState>
{
    void FaceAwayFromGazes(SimWorld world, bool refreshManaged = false);
}

internal interface IDragonsongMeteorsAi : IScenarioAi<DragonsongP2SanctityMeteorsState>
{
    void FinishFinalTowers();
    void End();
    void Tick(DragonsongP2SanctityMeteorsState state, SimWorld world, float delta);
    void Observe(ActionResolved resolved);
    void Observe(ActionReleased released);
}

internal interface IDragonsongUltimateEndAi : IScenarioAi<DragonsongP2UltimateEndState>
{
    void End();
    void Tick(DragonsongP2UltimateEndState state, SimWorld world, float delta);
    void Observe(ActionReleased released);
    void Observe(ActionResolved snapshot);
}

internal interface IDragonsongP3Ai : IScenarioAi<DragonsongP3DiveFromGraceState>
{
    void End();
    void ObserveOpening(SimEnemy boss);
    void Tick(DragonsongP3DiveFromGraceState state, SimWorld world, float delta);
    bool HoldingThroughThirdRay(SimCharacter member);
    void RefreshJumpFacing(int order);
    bool HoldingJumpFacing(SimCharacter member, float castSeconds = 0);
    void ObserveCombo(ActionReleased released);
    void Observe(ActionResolved resolved);
}

internal interface IDragonsongDeathAi : IScenarioAi<DragonsongP5DeathOfTheHeavensState>
{
    void Finale(SimWorld world);
    void BeginMeteorWindow(SimWorld world, float duration);
    void OnRangedRelease(SimWorld world, ActionReleased release);
    void Meteors(SimWorld world, float delta);
    void ObserveSalvation(Vector3[] positions);
    void ObserveCircles(SimWorld world);
    void FaceAwayFromGazes(SimWorld world, bool refreshManaged = false);
    float TimeToDetonation(SimWorld world);
    DragonsongMeteorLane RoomLane(SimWorld world);
    bool WantsLimitBreak(SimWorld world, SimCharacter member, out SimEnemy? aim);
    SimEnemy? Target(SimWorld world, SimCharacter source, IEnumerable<SimEnemy> candidates, bool melee);
    bool TryLimitBreak(SimWorld world, SimPartyNpc bot, bool sourceReady);
}

internal interface IDragonsongP7Ai : IScenarioAi<DragonsongP7State>
{
    Func<PartyRole> FirstTank { get; init; }
    PartyRole[] SwordOrder { get; }
    void Provoke(SimWorld world, PartyRole next, Func<SimEnemy?> boss);
    void PositionForSwords(SimWorld world, Vector3[] spots);
    void AdvanceSwords();
}