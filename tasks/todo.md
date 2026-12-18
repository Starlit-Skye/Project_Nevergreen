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
