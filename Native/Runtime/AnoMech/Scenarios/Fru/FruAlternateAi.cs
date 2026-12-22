using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru;

internal interface IFruDarklitAi : IScenarioAi<FruP4DarklitDragonsongState>
{
    void Run(FruP4DarklitDragonsongState state, SimWorld world, bool encounterOpening);
    void RegroupScholarAfterSomberDance(Vector3 oraclePosition);
}

internal interface IFruCrystallizeAi : IScenarioAi<FruP4CrystallizeTimeState>
{
    void Run(FruP4CrystallizeTimeState state, SimWorld world, bool encounterReturn);
    void Tick(FruP4CrystallizeTimeState state, SimWorld world, float delta);
}

internal interface IFruParadiseAi : IScenarioAi<FruP5ParadiseRegainedState>
{
    void Run(FruP5ParadiseRegainedState state, SimWorld world, float lineShift, Func<PartyRole?>? firstTank, float firstCleaveAt);
}