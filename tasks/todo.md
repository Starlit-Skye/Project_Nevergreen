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
