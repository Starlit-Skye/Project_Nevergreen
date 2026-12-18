# Tutorial Popup System

Owner: UI / Systems Team
Status: active
Last verified: 2026-12-15
Target build: Unknown

## Purpose
Provide an event-driven, profile-persistent tutorial popup system that teaches core combat and run mechanics once per player profile, displaying popups one at a time only after combat animations finish and the player regains input control.

## Scope
- In scope:
  - `TutorialPopUpData` ScriptableObject (`id`, `type` [`Core`/`Extra`], `title`, `text`) under `Nevergreen/Data/TutorialPopUp`.
  - `PlayerGameSettings` static accessor for PlayerPrefs-backed settings (`TutorialDisplayMode`: `None`/`Core`/`Extra`, default `Extra`, key `"TutorialDisplayMode"`).
  - `SettingsPanelController` UI controller syncing a `TMP_Dropdown` (`0 = None`, `1 = Core`, `2 = Extra`) with `PlayerGameSettings.TutorialDisplayMode` on `OnEnable()` and persisting selections via `OnTutorialDisplayModeChanged(int)`.
  - `TutorialIds` canonical string constants matching assets under `Assets/Data/Tutorial Popup/`.
  - `TutorialPopupManager` persistent `DontDestroyOnLoad` singleton handling event subscriptions, FIFO queueing, animation/input-control gating, centered UI instantiation, and profile-level seen tracking.
  - `TutorialUIController` popup prefab controller populating title/body text and handling dismissal.
  - Profile persistence via `SaveManager` (`ProfileSaveDataDTO.seenTutorialIds`, `ProfileSaveDataDTO.runCount`) and `TutorialPopupManager.SeenTutorialIds`.
  - All 12 event triggers (`TUT_C_01`–`TUT_C_06`, `TUT_E_01`–`TUT_E_06`).
- Out of scope:
  - Prefab authoring, scene object placement, and settings reset toggle.

## Source of Truth
- Code:
  - `Assets/Scripts/Data/TutorialPopUpData.cs`
  - `Assets/Scripts/Data/PlayerGameSettings.cs`
  - `Assets/Scripts/Data/TutorialIds.cs`
  - `Assets/Scripts/UI/TutorialPopupManager.cs`
  - `Assets/Scripts/UI/TutorialUIController.cs`
  - `Assets/Scripts/UI/SettingsPanelController.cs`
  - `Assets/Scripts/Data/SaveManager.cs` (`ProfileSaveDataDTO.seenTutorialIds`, `ProfileSaveDataDTO.runCount`, `GetRunCount`, `IncrementRunCount`, `SaveProfile`)
  - `Assets/Scripts/Data/CombatConfig.cs` (`GetStartRoomForTier`)
  - `Assets/Scripts/UI/MarionetteSelectionController.cs` (`OnSelectionOpened`)
  - `Assets/Scripts/UI/CeciliaSkillSelectController.cs` (increments run count on new run)
  - `Assets/Scripts/Prototype/CombatSceneBootstrap.cs` (`InitializeBattle`)
- Tests: `Assets/Editor/Tests/TutorialPopupManagerTests.cs`, `Assets/Editor/Tests/PlayerGameSettingsTests.cs`, `Assets/Editor/Tests/SettingsPanelControllerTests.cs`
- Data: `Assets/Data/Tutorial Popup/TUT_*.asset`

## Responsibilities
- Maintain a lookup dictionary from `TutorialPopUpData.id` to asset data, warning on empty or duplicate IDs.
- Listen to run-level (`RunSessionManager.OnExhaustionChanged`, `RunSessionManager.RoomComplete`) and combat-level (`BattleSystem` and per-`CombatCharacter`) events.
- Queue unseen tutorial requests FIFO and display at most one popup at a time.
- Gate popup display during active combat so popups only appear once `AnimationQueueProcessor.IsInputLocked` is `false` and `BattleSystem.IsWaitingForPlayerInput` is `true` (or after combat ends / outside combat).
- Instantiate the configured popup prefab under `"UICanvas"` (fallback: any Screen-Space `Canvas`), centered at `anchoredPosition = Vector2.zero` with `localScale = Vector3.one`, and initialize its `TutorialUIController`.
- Persist seen tutorial IDs in the encrypted profile save (`profile.dat`) without overwriting `bossChances`.

## Data Model
- `TutorialPopUpData` (ScriptableObject): `id` (`string`), `type` (`TutorialType`: `Core` or `Extra`, default `Core`), `title` (`string`), `text` (`string`).
- `PlayerGameSettings.TutorialDisplayMode` (`PlayerPrefs` key `"TutorialDisplayMode"`, default `TutorialDisplayMode.Extra`): `None` displays no tutorials; `Core` displays only `TutorialType.Core`; `Extra` displays all (`Core` + `Extra`). Filtered tutorials are skipped without being marked as seen. An already-open popup stays until dismissed.
- `ProfileSaveDataDTO.seenTutorialIds` (`List<string>`) and `ProfileSaveDataDTO.runCount` (`int`): serialized into `profile.dat` alongside `bossChances`.
- `TutorialPopupManager.SeenTutorialIds` (`IReadOnlyCollection<string>`): loaded from `SaveManager.LoadProfile()` in `Awake()`. `SaveManager.SaveProfile()` reads from `TutorialPopupManager.Instance.SeenTutorialIds` when active, or preserves existing disk entries from `LoadProfile()` when no manager instance exists.

## Trigger Contracts

| ID | Title | Event Hook | Condition |
|---|---|---|---|
| `TUT_C_01` | Combat | `BattleSystem.OnBattleStarted` | First combat (queued until player input control). |
| `TUT_C_02` | Protect Cecilia | `CombatCharacter.OnDamageTaken` | Character `CharacterId == "ceci"`, `currentHP > 0`, and `currentHP * 2 <= maxHP`. |
| `TUT_C_03` | Formation | `BattleSystem.OnBattleStarted` | Party count (`CurrentParty.Count`, Cecilia included) == `2`. |
| `TUT_C_04` | Party Management | `BattleSystem.OnBattleEnded(Victory)` -> `RunSessionManager.RoomComplete` | Victory recorded with party count == `2`; shown when room selection appears. |
| `TUT_C_05` | Piles | `CombatCharacter.OnStateChanged` | Any character enters `LifeState.Pile` and at least one enemy in `BattleSystem.EnemyTeam` is still `IsAlive`. |
| `TUT_C_06` | Exhaustion | `RunSessionManager.OnExhaustionChanged` | `ExhaustionLimit > 0` and `ExhaustionRound * 4 >= ExhaustionLimit * 3` (75%). |
| `TUT_E_01` | Focus on Damage | `MarionetteSelectionController.OnSelectionOpened` | First marionette selection screen opened. |
| `TUT_E_02` | Sustain Your Party | `RunSessionManager.RoomComplete` | `RunSessionManager.IsHealRoom(CurrentRoomData)` is `true`. |
| `TUT_E_03` | Chart Your Course Carefully | `BattleSystem.OnBattleEnded(Victory)` -> `RunSessionManager.RoomComplete` | Victory recorded with party count == `4`; shown when room selection appears. |
| `TUT_E_04` | Experiment with Your Party Composition | `MarionetteSelectionController.OnSelectionOpened` | `SaveManager.GetRunCount() >= 2`. |
| `TUT_E_05` | High Threat Targets | `BattleSystem.OnBattleStarted` | `RunSessionManager.RoomProgression >= CombatConfig.GetStartRoomForTier(EnemyEncounterTier.MidGame) + 2` (start of combat after 2 mid-game rooms). |
| `TUT_E_06` | Status Effects | `CombatCharacter.OnStatusApplied` | Any status applied with `succeeded == true`. |

## Timing Model
- Update domain: Purely event-driven (no `Update()` polling).
- Display gate:
  - Outside combat (`_activeBattleSystem == null`) or after battle end (`BattleState.BattleEnd`): shows immediately if no popup is active and `!IsInputLocked`.
  - During active combat: waits until `!animationQueue.IsInputLocked` and `battleSystem.IsWaitingForPlayerInput`.
  - Drains queued popups when `OnInputLockChanged(locked = false)`, `OnWaitingForPlayerInput`, `OnBattleEnded(Victory)`, or popup dismissal occurs.
- Scene unload: `SceneManager.sceneUnloaded` unsubscribes combat/character hooks and clears pending scene-local queue state.

## Determinism
- Required: Yes (for trigger thresholds and FIFO queue ordering).
- Strategy: Exact integer comparisons for 50% HP and 75% exhaustion; deterministic FIFO queue.

## Authority Model
- Single-player/offline: Client-authoritative singleton (`TutorialPopupManager.Instance`) persisting seen IDs locally via `SaveManager`.

## Performance Budget
- CPU: Negligible (event callbacks only, zero per-frame `Update()` cost).
- Memory: Dictionary of ~12 `TutorialPopUpData` references plus seen-ID hash set.

## Error Handling and Recovery
- Unknown tutorial ID: Logs a warning and ignores the request without marking seen.
- Missing `popupPrefab`, missing Screen-Space `Canvas`, or missing `TutorialUIController` on prefab: Logs an error, cleans up any stray instance, and does not mark the tutorial as seen.
- Duplicate manager instance on scene reload: Destroyed in `Awake()` without unsubscribing the active singleton.
- Defeat during combat: Clears pending victory state and unshown combat queue so combat tutorials do not appear over the defeat screen.

## Acceptance Tests
- Automated (`Assets/Editor/Tests/TutorialPopupManagerTests.cs`, 24 EditMode tests; `Assets/Editor/Tests/PlayerGameSettingsTests.cs`, 4 EditMode tests; `Assets/Editor/Tests/SettingsPanelControllerTests.cs`, 5 EditMode tests; `Assets/Editor/Tests/SaveManagerTests.cs`, 17 EditMode tests):
  - Unknown ID ignored; valid ID instantiates centered popup with populated title/body; seen-once enforcement; FIFO ordering.
  - All 9 trigger conditions and negative boundary cases (above 50% HP, non-Cecilia damage, resisted status, <75% exhaustion, limit == 0, non-heal room, party counts 1/2/4, defeat).
  - Victory triggers deferred until `RunSessionManager.RoomComplete`.
  - Input-lock gate holds queued popups while `AnimationQueueProcessor.IsInputLocked` is `true` and displays immediately upon unlock.
  - Profile persistence round-trip preserves both `seenTutorialIds` and `bossChances`.
- Playtest (manual after scene/prefab wiring):
  - Place `TutorialPopupManager` in MainMenu with `popupPrefab` and all `TutorialPopUpData` assets assigned.
  - Verify first combat, 2-marionette combat (Combat -> Formation), Cecilia <= 50% HP, Pile spawn, 75% Exhaustion, Heal Room completion, victory room-selection popups (2 and 4 marionettes), status effect application, and no repeats after restarting the application.

## Validation
- [x] Facts match current code/content
- [x] Timing, authority, and determinism are explicit
- [x] Unknowns are explicitly labeled
- [x] Acceptance tests are defined

