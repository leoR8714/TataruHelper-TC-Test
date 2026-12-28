using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Multiplayer;

// Room mechanic practice reuses the local dedicated scenario and stops with that block.
internal sealed class RoomFruMechanicPractice : IScenario
{
    internal IScenario Inner { get; }

    private RoomFruMechanicPractice(IScenario inner) => Inner = inner;

    internal static RoomFruMechanicPractice LightRampant() => new(new FruP2LightRampantScenario());
    internal static RoomFruMechanicPractice Relativity() => new(new FruP3UltimateRelativityScenario());
    internal static RoomFruMechanicPractice Apocalypse() => new(new FruP3ApocalypseScenario());
    internal static RoomFruMechanicPractice Darklit() => new(new FruP4DarklitDragonsongScenario { MechanicCastStart = true });
    internal static RoomFruMechanicPractice Crystallize() => new(new FruP4CrystallizeTimeScenario());

    public string Name => Inner.Name;
    public IPhase Phase => Inner.Phase;
    public IPhase PreparationPhase => Inner.PreparationPhase;
    public bool IncludesPullCountdown => Inner.IncludesPullCountdown;
    public bool SupportsSolo => Inner.SupportsSolo;
    public bool CanComplete => Inner.CanComplete;
    public bool FreezeOnPartyDeath => Inner.FreezeOnPartyDeath;
    public bool SupportsMultiplayer => true;
    public bool HoldCombatClock => Inner.HoldCombatClock;
    public IReadOnlyList<IScenarioAi> AiStrats => Inner.AiStrats;
    public float BgmSecondsAtStart => Inner.BgmSecondsAtStart;
    public IReadOnlyList<EnemySpawnConfig> OpeningEnemies(SimWorld world) => Inner.OpeningEnemies(world);
    public bool AcceptEntranceEnemy(SimEnemy enemy) => Inner.AcceptEntranceEnemy(enemy);
    public void Run(SimWorld world, int? selectedAi) => Inner.Run(world, selectedAi);
    public void Tick(float delta, float elapsed) => Inner.Tick(delta, elapsed);
    public void OnPlayerAction(PlayerAction action) => Inner.OnPlayerAction(action);
    public void OnRunEnd(SimWorld world) => Inner.OnRunEnd(world);
    public void DrawSettings() => Inner.DrawSettings();
    public bool HasPerPlayerSettings => Inner.HasPerPlayerSettings;
    public void DrawPerPlayerSettings() => Inner.DrawPerPlayerSettings();
    public void DrawMultiplayerSettings() => Inner.DrawMultiplayerSettings();
    public object? SettingsOverrides => Inner.SettingsOverrides;
    public IReadOnlyList<string> SettingsConflicts => Inner.SettingsConflicts;
    public void RunInstanceEvents(SimWorld world) => Inner.RunInstanceEvents(world);
    public void OnActionResolved(ActionResolved resolved) => Inner.OnActionResolved(resolved);
    public void OnActionReleased(ActionReleased released) => Inner.OnActionReleased(released);
    public void OnDamageApplied(DamageApplied damage) => Inner.OnDamageApplied(damage);
    public void OnStatusAdded(StatusAdded added) => Inner.OnStatusAdded(added);
    public void OnStatusLost(StatusLost lost) => Inner.OnStatusLost(lost);
    public void OnTetherEnded(TetherEnded ended) => Inner.OnTetherEnded(ended);
}
