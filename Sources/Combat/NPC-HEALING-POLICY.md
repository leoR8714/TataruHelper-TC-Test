# NPC healing practice policy

This pure policy proposes an action and target. It neither moves nor casts, spends MP, writes HP, or controls the local player. Generic immutable target tokens allow the owned combat service's identity tokens without introducing native dependencies into the data layer.

The caller explicitly supplies an owned-NPC source flag, owned living party HP snapshots, source-aware Regen refresh state, and practice thresholds. Targets with full HP, invalid HP bounds, zero HP, missing ownership or non-party relation are excluded. The lowest fractional HP is treated first. WHM emergency targets use Cure II; stable deficits may receive Regen if that source needs a refresh. SCH uses Physick. Stable targets already carrying this source's Regen do not provoke repeated refreshes; if all injured targets already carry it, direct healing addresses the remaining deficit. The thresholds are configurable practice policy, not retail rules or calibrated clinical predictions of future damage. No predicted damage or GodMode healing demand is fabricated.

## CN source definitions

`cn-player-actions.raw.json`, game `2026.10.06.0000.0000`, executable SHA256 `958B78E278AD896493C484EB313FF605AB41EDEFEF74F92B0EE078E69B281BF9`, contains typed local Action and ActionTransient rows:

| Action | Level90 branch | Base cast | Base recast | Range | Cost type/value | Cooldown |
|---|---:|---:|---:|---:|---:|---:|
| Cure II 135 | WHM24, potency800 at level85+ (otherwise700) | 2000ms | 2500ms | 30 | 3 / 10 | 58 |
| Physick 190 | SCH28, potency450 at level85+ (otherwise400) | 1500ms | 2500ms | 30 | 3 / 4 | 58 |

Cost type3 is the existing percentage-of-maximum-MP contract: at the supported10000 maximum these values are1000 and400MP. The helper retains raw cost fields rather than spending MP. Both permit self/party/alliance/ally, reject hostile targets, require line of sight, and do not require facing. This policy deliberately selects only owned party targets. Cure II has ActionProcStatus2; no Freecure proc, cost waiver or unknown buff is inferred. Actual cast/recast speed scaling, cooldown, MP ownership, LOS/range, target survival, modifier completeness, numeric formula and final native settlement remain shared scheduler/service admission responsibilities.

Regen137 uses the separately reviewed `CombatPeriodicDefinitions` and its source-aware `NeedsRefresh`. An injured local player may be a healing target, but the player is never an automatically operated source. Missing or absent incoming damage leaves full-health actors alone. A direct recommendation is still a cast (Cure II2s or Physick1.5s before scaling), not an invented instant emergency spell.

## Encounter and room recovery (2026-12-28)

LAN resurrection remains owned by Multiplayer. This combat port only supplies the shared recovery selector and confirmed HP/shield forecast used by local encounters.

The Dragonsong and synchronized encounter controllers evaluate confirmed HP and shield amounts for human and AI seats. Healing priority tier 0 keeps the encounter's existing checks and adds a 30% emergency check on previously uncovered paths. Tiers 1–4 raise the minimum injury threshold to 75%, 82%, 89% and 95%. A higher existing threshold and imminent damage deadlines take precedence. These are practice settings. Changing priority does not change potency or grant resources. The TC published defaults remain damage +2%, healing +15%, priority 0, auto-stop off.

When an ally falls while a different player is in danger, a healer with a usable recovery action first checks incoming lethal damage and living seats at or below 30% effective HP. Range, movement windows, available resources and the current job model still govern admission.

## Owned party combat

2026-12-28 · In numerical TOP, TEA and other `ICombatEncounter90` runs, NPC healers and a delegated healer check predicted lethal hits first. If there is no such hit, a living party member at or below 30% of maximum HP including confirmed shields needs urgent recovery. TOP still honors the HP cap, effective invulnerability and Magic Number rules supplied by the encounter. Routine downtime alone cannot suppress this check. A reachable White Mage can spend an unreserved Benediction. The ordinary job model still checks range, movement, recasts, resources and application.

* A direct heal that has already left the caster can defer another routine cast for up to 1.25 s while the original recipient awaits application. An assigned hit within three seconds still permits both healers to act. The lethal forecast never counts a future heal as HP.
* Above 45% effective HP, avoid duplicating pending healing. With an attack target and no assigned hit within five seconds, a Scholar can give a reachable automated co-healer one GCD to cover a stable injury before casting Physick or Adloquium. The timer expires after 2.5 s even if the wound persists. Above the 55% threshold, an active Regen or Medica II with more than three seconds left, or a released fairy heal that will bring the recipient to 70% within 1.1 s, can also defer routine recovery. These thresholds are practice choices.
* `CombatPartyRecovery` is the shared selector for forecast hits, injury lists, range, residual HP and group-heal usefulness. Dragonsong resurrection stays in its scenario module and calls the same forecast. The player and NPC still use their own input and release paths. Manual players retain control.

* Check actual recipients before spending MP. Count reachable living members with a meaningful deficit, keep a planned shield when protection is missing, and check the caster's existing Medica II and confirmed Galvanize before refreshing. A known fatal hit can require topping off a member above the routine threshold.
* Track a released heal only while its original sequence awaits application to that recipient. A direct heal already being cast or applied can defer a second direct heal above 45% HP when more than three seconds remain before the hit. The forecast credits no unconfirmed HP or shield. Low HP or a nearer deadline can justify both healers acting together. The cast scheduler can still interrupt a redundant basic cure before its slidecast window.
* When a group action cannot reach enough injured members, consider a direct heal within range. Honor movement, planned mitigation, resource reservations, the job lock and surrender. A refused automatic support start can leave an ordinary attack available. An accepted input always owns its turn.
* A Scholar pet command requires the current confirmed summon to be ready.

The thresholds are practice choices. The shared job model owns MP, recasts and effects.

## Current native integration and limits

`ClientCombatRuntime` uses an explicit practice threshold of60% HP and minimum1000 missing HP, with support selection before hostile target selection. The existing scheduler preserves cast/recast/MP, movement cancellation and per-run identity guards. Direct healing uses the shared level90 candidate healing formula; Regen uses its separate snapshot and source-aware periodic service. Current range checks use actual positions and hitboxes. There is no independent line-of-sight readback yet; open-arena validation does not establish correctness through walls or other occlusion. Proc-driven free costs, full healer rotations, AoE healing, shields and emergency cooldowns remain unsupported.

Actual native verification is recorded in `Evidence/native-online/healing-combat-followup-20261025.json`. A fixed one-shot synthetic nonlethal injury is only exposed through the development CLI during early unprotected local P1. It is absent from normal mechanic definitions and Unity controls. Its pre-defense100000 input, identity mitigation/variance and shield-free context are artificial test inputs, not DSR numbers. Benchmark armor/TEN and the sourced tank passive are explicit fixture inputs, not a native armor observation. The resulting actual HP loss was followed by Cure II and positive Regen recovery, with native status158 attributed to the correct WHM. NPC Physick has combined fake-transport coverage; it was not live-tested in this batch.
