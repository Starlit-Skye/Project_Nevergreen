# Task: TutorialPopupManager & TutorialUIController

## Checklist
- [x] **0. Inspect existing TutorialPopUpData assets and architecture hooks**
- [x] **1. Create `TutorialIds` and `TutorialUIController`**
  - [x] `Assets/Scripts/Data/TutorialIds.cs` matching existing asset IDs (`TUT_C_01`–`TUT_C_06`, `TUT_E_02`, `TUT_E_03`, `TUT_E_06`)
  - [x] `Assets/Scripts/UI/TutorialUIController.cs` (`Setup`, title/body population, close button & callback)
- [x] **2. Implement profile persistence for seen tutorials**
  - [x] Add `seenTutorialIds` to `ProfileSaveDataDTO` in `SaveManager.cs`
  - [x] Track seen tutorial IDs inside `TutorialPopupManager` (`_seenTutorialIds`, loaded from profile in `Awake()`)
  - [x] Update `SaveManager.SaveProfile()` to persist both `bossChances` and `TutorialPopupManager.Instance.SeenTutorialIds` (preserving disk entries when `Instance == null`)
- [x] **3. Implement `TutorialPopupManager`**
  - [x] `Assets/Scripts/UI/TutorialPopupManager.cs` (`DontDestroyOnLoad` singleton, lookup, FIFO queue, canvas instantiation centered at `Vector2.zero`, input-control gate, run-level & combat-level event triggers)
- [x] **4. Wire `CombatSceneBootstrap`**
  - [x] Call `TutorialPopupManager.Instance?.SubscribeToBattle(battleSystem)` in `CombatSceneBootstrap.InitializeBattle()`
- [x] **5. Add EditMode Unit Tests & Verify**
  - [x] Create `Assets/Editor/Tests/TutorialPopupManagerTests.cs` covering lookup, queue, seen-once, all 9 triggers, RoomComplete victory timing, input-lock gating, and profile persistence round-trip
  - [x] Compile cleanly and run `TutorialPopupManagerTests`, `SaveManagerTests`, and `CombatSceneBootstrapFormationTests` (EditMode)
- [x] **6. Documentation**
  - [x] Create `Docs/specs/systems/SYSTEM_SPEC_TUTORIAL_POPUP.md`
  - [x] Add review summary to `tasks/todo.md`

## Review
- **Implementation**:
  - Created `TutorialIds` (`Nevergreen.Data`) with exact constants matching existing `Assets/Data/Tutorial Popup/TUT_*.asset` IDs.
  - Created `TutorialUIController` (`Nevergreen.UI`) to populate `titleText`/`bodyText` and destroy the popup + invoke the dismissal callback on close.
  - Extended `ProfileSaveDataDTO` / `SaveManager.SaveProfile()` and added `RunSessionManager.SeenTutorialIds` so seen tutorials persist in `profile.dat` alongside `bossChances` without overwriting either field.
  - Created `TutorialPopupManager` (`Nevergreen.UI`) as a `DontDestroyOnLoad` singleton subscribing to run-level (`OnExhaustionChanged`, `RoomComplete`) and combat-level (`BattleSystem`, `AnimationQueueProcessor`, per-`CombatCharacter`) events, gating popup display until animations complete and player input control is active, centering instantiated popups in `UICanvas`, and draining queued popups FIFO.
  - Wired `TutorialPopupManager.Instance?.SubscribeToBattle(battleSystem)` into `CombatSceneBootstrap.InitializeBattle()`.
  - Documented the system in `Docs/specs/systems/SYSTEM_SPEC_TUTORIAL_POPUP.md`.
- **Verification**:
  - `assets-refresh` compiled cleanly with zero errors.
  - `PlayerGameSettingsTests` (EditMode): **4 / 4 passed** (`0` failed).
  - `SettingsPanelControllerTests` (EditMode): **5 / 5 passed** (`0` failed).
  - `TutorialPopupManagerTests` (EditMode): **24 / 24 passed** (`0` failed) — includes all 12 tutorials, Piles alive-enemy guard, and `TutorialDisplayMode` (`None`/`Core`/`Extra`) filtering.
  - `SaveManagerTests` (EditMode): **17 / 17 passed** (`0` failed) — includes `runCount` persistence.
  - `CombatSceneBootstrapFormationTests` (EditMode): **3 / 3 passed** (`0` failed).


---

# Task: Move audio-setting persistence into `PlayerGameSettings` (v2)

## Checklist
- [x] **1.** Audited `Assets/**/*.unity`, `*.prefab`, `*.asset`, and `*.cs` for `SaveVolume` and `AudioConfig` volume field usages (none outside `AudioManager.cs` and `AudioConfig.cs`; `GlobalAudioConfig.asset` previously had `sfxVolume: 0.7`, overridden per approved `1f` default).
- [x] **2.** Added `Audio Settings` section to `Assets/Scripts/Data/PlayerGameSettings.cs` (`MasterVolumeKey`, `BgmVolumeKey`, `SfxVolumeKey`, `Default*Volume = 1f`, clamped `MasterVolume` / `BgmVolume` / `SfxVolume` properties with `NaN` fallback and `PlayerPrefs.Save()`).
- [x] **3.** Updated `Assets/Scripts/Data/AudioConfig.cs`: removed serialized volume fields and exposed read-through `MasterVolume`, `BgmVolume`, and `SfxVolume` properties delegating to `PlayerGameSettings`.
- [x] **4.** Updated `Assets/Scripts/Audio/AudioManager.cs`: added private mixer parameter constants, updated `ApplySavedVolumes()` to read via `AudioConfig` properties, removed `SaveVolume`, and verified zero `PlayerPrefs` references remain.
- [x] **5.** Extended `Assets/Editor/Tests/PlayerGameSettingsTests.cs` with 6 EditMode tests covering defaults, round-trip persistence, assigned clamping, corrupt stored value clamping/`NaN` fallback, backwards-compatible keys, and `AudioConfig` read-through (with full `SetUp`/`TearDown` backup/restore).
- [x] **6.** Updated `Docs/specs/systems/SYSTEM_SPEC_AUDIO.md` to document `PlayerPrefs` via `PlayerGameSettings` as source of truth and `AudioConfig` read-through properties.
- [x] **7.** Verified compilation (`assets-refresh`, zero compile errors in `console-get-logs`) and ran EditMode test suites (`tests-run`).

## Review
- **Implementation**:
  - `PlayerGameSettings` (`Nevergreen.Data`) now owns `MasterVolume`, `BgmVolume`, and `SfxVolume` backed by `"MasterVolume"`, `"BGMVolume"`, and `"SFXVolume"` keys with `1f` defaults and `[0, 1]` clamping (+ `NaN` safety).
  - `AudioConfig` exposes read-through `MasterVolume`, `BgmVolume`, and `SfxVolume` properties delegating directly to `PlayerGameSettings` (removing the duplicate serialized volume fields).
  - `AudioManager` reads volumes through `config.MasterVolume` / `config.BgmVolume` / `config.SfxVolume`, defines private mixer parameter constants decoupled from persistence keys, removes `SaveVolume`, and has zero `PlayerPrefs` references.
  - Updated `Docs/specs/systems/SYSTEM_SPEC_AUDIO.md` to match the new architecture.
- **Verification**:
  - `assets-refresh`: succeeded with zero compilation errors in Unity Console.
  - `PlayerGameSettingsTests` (EditMode): **10 / 10 passed** (`0` failed).
  - `AudioManagerTests` (EditMode): **8 / 8 passed** (`0` failed).
  - `BattleMusicControllerTests` (EditMode): **3 / 3 passed** (`0` failed).
  - `MainMenuMusicTests` (EditMode): **2 / 2 passed** (`0` failed).
  - `SettingsPanelControllerTests` (EditMode): **5 / 5 passed** (`0` failed).


---

# Task: Volume sliders in `SettingsPanelController`

## Checklist
- [x] **1.** Added `masterVolumeSlider`, `bgmVolumeSlider`, `sfxVolumeSlider` serialized fields, `OnEnable` sync (`SetValueWithoutNotify`), real-time `OnMasterVolumeChanged`/`OnBgmVolumeChanged`/`OnSfxVolumeChanged` handlers (writing `PlayerGameSettings` and calling `AudioManager.Instance.ApplySavedVolumes()`), and `internal static` `SliderToVolume`/`VolumeToSlider` helpers in `Assets/Scripts/UI/SettingsPanelController.cs` (with `Assets/Scripts/AssemblyInfo.cs` exposing internals to `Assembly-CSharp-Editor`).
- [x] **2.** Extended `Assets/Editor/Tests/SettingsPanelControllerTests.cs` with 7 EditMode tests covering slider sync on open, external change re-sync, volume persistence, null safety, and default-relative conversion math (including `0.7f` default -> `0.8f` slider = `0.56f`).
- [x] **3.** Skipped `MainMenu.unity` slider layout/wiring per user direction ("ill add it myself").
- [x] **4.** Updated `Docs/specs/systems/SYSTEM_SPEC_PLAYER_GAME_SETTINGS.md` and `Docs/specs/systems/SYSTEM_SPEC_AUDIO.md`.
- [x] **5.** Verified clean compilation (`assets-refresh`) and ran EditMode test suites (`tests-run`).

## Review
- **Verification**:
  - `assets-refresh`: compiled cleanly with zero script compilation errors.
  - `SettingsPanelControllerTests` (EditMode): **12 / 12 passed** (`0` failed).
  - `PlayerGameSettingsTests` (EditMode): **10 / 10 passed** (`0` failed).
  - `AudioManagerTests` (EditMode): **8 / 8 passed** (`0` failed).


---

# Plan: Move/Shuffle multi-target visual coalescing + new mover visual (2026-12-23)

Scope: `Move` and `Shuffle` statuses (both route through `BattleSystem.ExecuteMoveAndShift` -> `FormationManager.ExecuteMoveAndShift`).
Status: PLAN ONLY - awaiting approval. No code changed.

## Background (verified in code)
- `MoveStatusInstance` / `ShuffleStatusInstance` `OnAdded` call `ExecuteMoveAndShift` once per affected target, inside the `SkillExecutor.Execute` loop (between `BeginBatch` / `EndBatch`).
- Each call updates `rank` immediately (logical, correct and sequential) AND builds a new `ParallelStep` of `DOMoveX` tweens (visual). Inside a batch, `Enqueue` diverts it into `_UI_Batch`, which plays AFTER `skillAnimParallel`.
- With N moves in one skill, a bystander can receive N `DOMoveX` tweens on the same transform (intermediate + final ranks). Tweens are created paused and all start together, so result = flicker / last-writer-wins, not a guaranteed clean slide to the final rank.
- Other callers of `ExecuteMoveAndShift`: manual Move (`SubmitMoveAction`, `playMoveAnimation: true`), summon, GodEye (default `playMoveAnimation: false`). These must keep working.

## Design decision
Logical rank resolution stays immediate and per-call. Visual emission is separated from logic and deferred ("pending visual moves"), then flushed ONCE per skill execution.

---

## STEP 1 - Fix: coalesce visuals for multiple moves in one skill (no visual style change yet)
Goal: each character gets at most ONE position visual per skill execution, targeting their FINAL rank. Look/feel stays as today (everyone slides, in `_UI_Batch`, after the skill animation).

### 1.1 FormationManager: add deferred-visual mode
- [x] Add a "capture" scope API on `FormationManager`, e.g. `BeginVisualCapture()` / `EndVisualCapture(...)`.
- [x] While capture is active, `ExecuteMoveAndShift` still reassigns `rank` immediately but does NOT create `DOTweenStep`s / enqueue. It records `startX` per character the first time they change (e.g. `Dictionary<CombatCharacter, float> _capturedStartX` or just the set of touched characters).
- [x] While capture is NOT active (manual Move, summon, GodEye): behavior unchanged (immediate enqueue, including `playMoveAnimation` AnimatorStep for the mover).
- [x] `EndVisualCapture` computes, for every touched character, `finalX = GetXPositionForCharacter(c)`; skips characters whose final X equals their start X (moved away and back); returns/emits one `DOTweenStep` (`DOMoveX`, 0.5s) per remaining character in a single `ParallelStep`.
- [x] Also record the mover set (characters that were the `mover` argument) - needed in Step 2, harmless in Step 1.

### 1.2 BattleSystem: expose the scope
- [x] Add pass-through methods on `BattleSystem` (it owns `_formationManager`): `BeginFormationVisualCapture()` / `EndFormationVisualCapture()`.

### 1.3 SkillExecutor: wrap the effect loop
- [x] Call begin-capture right after `BeginBatch(...)` (before the hit/target loops), end-capture just before `EndBatch()` so the coalesced `ParallelStep` is enqueued into `_UI_Batch` exactly where per-call steps went before.
- [x] Ensure end-capture runs even if an effect throws (try/finally) so the manager never stays in capture mode.
- [x] Ensure it is a no-op when `_animationQueue == null` (tests) - ranks still update, nothing enqueued.
- [x] Riposte / nested `Execute` calls: capture must not nest incorrectly. Use a depth counter or make nested begin a no-op; flush only at outermost end.

### 1.4 Shuffle / Move
- [x] No change needed in `ShuffleStatusInstance` / `MoveStatusInstance` - they already go through `ExecuteMoveAndShift`. Verify by test only.

### 1.5 Tests (EditMode, `Assets/Editor/Tests/MoveTests.cs`, extend existing fixture/reflection setup)
- [x] AoE Move on 2+ targets in one capture scope: each character has exactly ONE `DOTweenStep` in the enqueued batch; final `rank` values match sequential logical result.
- [x] Same character moved twice (multi-hit): one tween, to final rank X, none to the intermediate rank.
- [x] Character moved away then back: no tween emitted.
- [x] Shuffle (seeded RNG) on multiple targets: same assertions.
- [x] Capture not active: existing tests (`MoveOption_*`, `NonMoveOption_*`) still pass unchanged.
- [x] Capture ended on exception: manager returns to non-capturing state.
- [x] Run full EditMode suite via `tests-run`; check `console-get-logs` for errors.

### 1.6 Docs
- [x] `MECHANIC_SPEC_STATUS_MOVE.md`: add "Visual timing" to Timing Model (logical = instant; visual = queued after skill animation, coalesced per skill execution), add edge case for multi-target/multi-hit, add new tests to Acceptance Tests, bump `Last verified`.
- [x] Check/update `SYSTEM_SPEC_ANIMATION_RUNTIME.md` only if it describes move batching.

Exit criteria for Step 1: no behavior change for single-target Move/manual Move; AoE Move/Shuffle yields one clean tween per character to the final rank; all tests green.

---

## STEP 2 - New visual: mover teleports after animation, others slide during animation
Prerequisite: Step 1 merged and green.

Target behavior (skill-applied Move/Shuffle only):
- Attack/flinch animations play normally in `skillAnimParallel`.
- Non-mover teammates whose rank changed SLIDE (`DOMoveX`) concurrently with that animation (steps added to `skillAnimParallel`).
- Moved characters (mover set) and any character that flinches/acts in this skill are NOT tweened; they TELEPORT to final X via an `ActionStep` after `skillAnimParallel` finishes (in `_UI_Batch`).
- Manual Move / summon / GodEye: unchanged (all slide as today).

### 2.1 Decide flush policy (small design points to confirm before coding)
- [ ] Who counts as "teleporting"? Proposed: mover set (hit by Move/Shuffle) UNION characters with a flinch `AnimatorStep` in this skill UNION the skill user (if user was shifted). Prevents root-tween + sprite-animation stacking.
- [ ] Teleport = set `transform.position.x` to final X (preserve y/z). Use `ActionStep` so it fires when the batch starts.
- [ ] Overlap risk: a sliding teammate may cross a mover's old spot before the mover teleports. Accept (visual only) unless it looks bad in playtest.

### 2.2 FormationManager
- [ ] Extend `EndVisualCapture` to take (or return) two outputs: `slideSteps` (non-teleport characters) and `teleportSteps` (`ActionStep`s). Teleport set passed in by caller (mover set + flinchers).
- [ ] Keep the 0.5s slide duration; consider matching it to `skillAnimParallel.ExpectedDuration` only if playtest shows mismatch (not in scope by default).

### 2.3 SkillExecutor
- [ ] Add slide steps to `skillAnimParallel` (valid because it is enqueued before the effect loop and only starts on the next processor `Update`). Guard `skillAnimParallel != null`.
- [ ] Add teleport `ActionStep`s into `_UI_Batch` (i.e. enqueue between begin/end batch as today).
- [ ] Collect flincher set from the existing `AnimatorStep("hit_..."/"guard_flinch_...")` creation sites so they can be passed to capture end. Note: flinch steps are appended during the loop, so compute the teleport set at end-capture time.
- [ ] Edge: if `skillAnimParallel == null` (no animation queue) skip visuals entirely.

### 2.4 Tests
- [ ] Skill Move on single target: mover has `ActionStep` (no `DOMoveX`), other shifted teammates have `DOTweenStep` inside `skillAnimParallel`.
- [ ] AoE Move/Shuffle: every moved target teleports once; bystanders slide once.
- [ ] Flinching non-mover that gets shifted by someone else's Move: teleports (not slides).
- [ ] Teleport lands at final X after `skillAnimParallel` completes (simulate queue ticks or assert step ordering).
- [ ] Manual Move: still slides, still plays mover AnimatorStep (existing tests).
- [ ] Playtest checklist in Unity (PlayMode, manual): pull + push, small team, size-2 characters, enemy-skill path (`QueueEnemySkill` deferred execute), Riposte.

### 2.5 Docs
- [ ] `MECHANIC_SPEC_STATUS_MOVE.md`: document the new visual contract (mover teleports after animation, others slide during), update State Model (`Displacing` visual for mover = teleport), tests list, `Last verified`.

---

## Risks / Open questions
1. Size-2+ characters: `GetXPositionForCharacter` averages occupied ranks - capture must use it for final X (already planned).
2. Enemy skills run inside a deferred `ActionStep` (`QueueEnemySkill`); capture scope is inside `Execute`, so unaffected, but verify.
3. Riposte nested inside `Execute` - depth-counted capture (1.3).
4. `StatusType.Move` failing resistance -> no `OnAdded` -> no rank change -> nothing captured (verify test).

## Review (to fill in after implementation)
- _pending_

---

# Task: Simulation / Presentation split (Option 3, practical path)
Plan: see presentation_refactor_plan.md (artifact). Implemented Phases 0–6 (Phase 7 deferred per user).

## Checklist
- [x] **0. Baseline + characterization tests** (Baseline: 903/905 passed; 2 pre-existing unrelated `SettingsPanelControllerTests` failures)
- [x] **1. Contract + recorder** (`CombatEvents.cs`, `SkillExecutionReport.cs`, `CombatEventRecorder.cs`, `ICombatPresenter.cs`)
- [x] **2. Record alongside old path** (nested scopes in `SkillExecutor`, periodic DoT/HoT scope in `BattleSystem`)
- [x] **3. CombatPresentationDirector for skills** (`CombatPresentationDirector.cs`, `ImmediatePresenter`; removed all Animator/ParallelStep/riposte_counter choreography from `SkillExecutor`)
- [x] **4. Deaths + lifecycle** (director owns `Deaths Parallel` / `Finalize Deaths`; stripped `CharacterLifecycleManager` to state transitions; removed `ExtractActiveBatch` / `OnBatchEnded`; rewrote `DeathAnimationParallelTests`)
- [x] **5. HPBar + CombatUI passive views** (`ICombatHealthBarView` / `ICombatPresentationView`; removed all character event + queue subscriptions from `HPBar` and `CombatUI` combat handlers; updated `StatusIconTests` and `DotAttackScalingTests`)
- [x] **6. Docs + cleanup** (updated `SYSTEM_SPEC_ANIMATION_RUNTIME.md`, `MECHANIC_SPEC_STATUS_RIPOSTE.md`; added `CombatPresentationDirectorTests.cs`)
- [ ] **7. (Optional / Deferred)** Death interrupts flinch (ready to add in `CombatPresentationDirector.ResolveFlinchInterrupter`)

## Review
- Full EditMode suite: **907 / 909 passed** (+4 new `CombatPresentationDirectorTests`, zero regressions; only the 2 pre-existing `SettingsPanelControllerTests` failures remain).


---

# Task: Bound Summons Die After Their Summoner (God Eye & Rose Knight)

## Checklist
- [x] **1.** Added private `_boundSummons` dictionary in `CharacterLifecycleManager`, extended `RegisterSpawnedCharacter(character, boundToSummoner = null)`, cleared in `Initialize`, and added `KillBoundSummons` at the end of `FinalizeDefeat` (extracting bound summons before state transition to avoid EditMode fake-null, killing via `TakeDamage(currentHP, isCritical: true)` after state transition so Victory does not fire prematurely). `CombatCharacter` left untouched.
- [x] **2.** Forwarded optional `boundToSummoner = null` parameter in `BattleSystem.RegisterSpawnedCharacter`.
- [x] **3.** Opted in `GodEyeController` and `RoseKnightController` (`_battleSystem.RegisterSpawnedCharacter(allyCombat, _self)`), keeping `LivingFragmentsStatusInstance` persistent.
- [x] **4.** Added `Assets/Editor/Tests/BoundSummonTests.cs` (7 tests including deferred PlayMode queue-ordering verification) and extended `GodEyeAITests.cs` and `RoseKnightAITests.cs`.
- [x] **5.** Updated `Docs/specs/mechanics/MECHANIC_SPEC_MID_COMBAT_SUMMONING.md` and `Docs/specs/mechanics/MECHANIC_SPEC_COMBAT_CORE.md`.
- [x] **6.** Verified compilation (`assets-refresh`) and EditMode test suites (`tests-run`).

## Review
- **Implementation**:
  - Kept `CombatCharacter` completely unaware of summoning ownership; ownership lives strictly inside `CharacterLifecycleManager._boundSummons`.
  - Fixed a Unity EditMode fake-null edge case caught by tests: `_boundSummons.Remove(character, out var boundSummons)` now runs before `character.state = LifeState.Destroyed` (which can synchronously `DestroyImmediate` the GameObject in headless EditMode), while `KillBoundSummons(boundSummons)` still runs *after* the state transition to guarantee boss-then-adds ordering and no premature Victory.
- **Verification**:
  - `assets-refresh`: compiled cleanly with zero script errors.
  - `BoundSummonTests` (EditMode): **7 / 7 passed** (`0` failed).
  - `GodEyeAITests` (EditMode): **8 / 8 passed** (`0` failed).
  - `RoseKnightAITests` (EditMode): **13 / 13 passed** (`0` failed).
  - `DeathAnimationParallelTests` (EditMode): **4 / 4 passed** (`0` failed).
  - `LivingFragmentsTests` (EditMode): **3 / 3 passed** (`0` failed).
  - `CombatPresentationDirectorTests` (EditMode): **7 / 7 passed** (`0` failed).
