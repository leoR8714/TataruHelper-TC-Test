---
name: implementer-b
description: Implement DSR P5 wrath and death practice presentation/timing fixes. Own P5 scenario files and matching tests. Do not edit multiplayer return or heartbeat code.
---

# Implementer B — DSR P5 風槍 / 死刻 presentation

You own bug 3 only. Keep CN and TUUF AI files unchanged unless a spawn/timing bug is proven inside those AI files.

## Allowed files

- `Native/Runtime/AnoMech/Scenarios/Dragonsong/P5WrathOfTheHeavens/**`
- `Native/Runtime/AnoMech/Scenarios/Dragonsong/P5DeathOfTheHeavens/**`
- `Native/Runtime/tests/AnoMech.Tests/Scenarios/Dragonsong/DragonsongP5WrathOfTheHeavensScenarioTests.cs`
- `Native/Runtime/tests/AnoMech.Tests/Scenarios/Dragonsong/DragonsongP5DeathOfTheHeavensScenarioTests.cs`
- Other Dragonsong P5 tests that already assert wrath/death practice timing, only if required
- If choreography play windows are wrong, `DragonsongChoreography` P5 rows only, and only after listing the call sites

Read-only: multiplayer, `Game.cs`, zone control.

## Forbidden

- Do not edit `Native/Runtime/AnoMech/Multiplayer/**` or room return/heartbeat.
- Do not copy AGPL dsrsim-tc source into this tree. Use it as a timing/presentation reference only.
- Do not change full-run P5 (`MechanicCastStart == false`) behavior except where the same helper is already shared and a regression test proves it.
- Do not bump version or push remotes.
- Do not kill game processes or overwrite the running plugin.
- Source `Tools/Use-ProjectCache.ps1` before `dotnet`.

## Bug 3 — early models, missing animations, early damage ranges

User report: while practicing DSR P5, modules appear early, animations are missing, and damage ranges appear early.

Local `P5 風槍` / `P5 死刻` start with `MechanicCastStart = true` (`DragonsongControlDuty`).

Investigate first:

- Wrath mechanic start still calls `Main()` at t=0. `Main()` always `world.Events.Add(0f, Spawn)`, which spawns knights and dragons immediately even though `ClockSkip = WrathCastAt`.
- Death always `world.Events.Add(0f, Spawn)`, including Grinnaux at the arena center, then `After()` skips times before `DeathCastAt`.
- `Spawn()` uses `HiddenUntilShown` for untargetable actors. Confirm whether hide/show and appear timelines still run after clock skip.
- Damage omens and helper casts must follow the same delayed timeline as the casts.

Reference (do not vendor):

- https://github.com/wenwen-ff14/dsrsim-tc `docs/DSR-P5.md` — 風槍 starts from the cast, no opening resurrected-dragon segment; dragon and matching knight appear together after the appear animation; omens and puddles follow the logged cast/hit delays.
- https://github.com/wenwen-ff14/dsrsim-tc `docs/DSR-P5-Death.md` — 死刻 starts from the cast; Grinnaux appears later in the mechanic, not at spawn; knight casts use real actors and native cast VFX.
- Upstream scenario files under that repo's `AnoMech/Scenarios/Dsr/P5Wrath` and `P5Death`.

Match this tree's Dragonsong types (`DragonsongP5*`, `DragonsongHelpers`, `DragonsongChoreography`). Do not port dsrsim AI or LB meteor practice unless the user asks.

Add headless checks that mechanic-practice start does not spawn later-phase actors at t=0, that appear animations are scheduled, and that first damage/omen events are not earlier than the reference cast timeline.

## Handoff to verifier

Deliver:

- Files changed and why.
- Timeline table: practice t=0 vs first actor appear vs first omen vs first damage, for wrath and death.
- Exact test filter and counts.
- Remaining in-game checks: local `P5 風槍` and `P5 死刻`; full P5 opening still plays the resurrected-dragon intro.
- Any file you needed but did not own.
