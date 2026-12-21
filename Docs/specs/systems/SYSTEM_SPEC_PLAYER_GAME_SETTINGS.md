# Player Game Settings System

Owner: Engineering
Status: active
Last verified: 2026-12-21
Verified commit: 1e5b1e82aa7e71cde1bfd5b1139ce86772be9cf9 (pending current working tree changes)
Target build: Unity 6000.3.9f1 (Windows)

## Purpose
Provide a single, centralized `PlayerPrefs`-backed source of truth for client-side player preferences (tutorial display mode and audio volume levels), decoupling persistence keys and validation from UI controllers, ScriptableObjects, and runtime managers.

## Scope
- In scope:
  - `PlayerPrefs` key and default constants for tutorial and audio settings.
  - Read/write accessors with validation, clamping, and immediate persistence (`PlayerPrefs.Save()`).
  - Tutorial display filtering helper (`ShouldDisplayTutorial`).
  - Integration contracts for `SettingsPanelController`, `TutorialPopupManager`, `AudioConfig`, and `AudioManager`.
- Out of scope:
  - Run or profile progression persistence (handled by `SaveManager` / `profile.dat`).
  - Audio mixing, playback, or dB conversion (handled by `AudioManager`).
  - Settings UI scene layout/visual styling (wired in scene to `SettingsPanelController`).
  - Keybindings, graphics, or localization settings (not yet implemented).

## Source of Truth
- Code: `Assets/Scripts/Data/PlayerGameSettings.cs` (`Nevergreen.Data.PlayerGameSettings`, `Nevergreen.Data.TutorialDisplayMode`)
- Consumers:
  - `Assets/Scripts/UI/SettingsPanelController.cs` (`Nevergreen.UI.SettingsPanelController`)
  - `Assets/Scripts/UI/TutorialPopupManager.cs` (`Nevergreen.UI.TutorialPopupManager`)
  - `Assets/Scripts/Data/AudioConfig.cs` (`Nevergreen.Data.AudioConfig`)
  - `Assets/Scripts/Audio/AudioManager.cs` (`Nevergreen.Audio.AudioManager`)
- Tests:
  - `Assets/Editor/Tests/PlayerGameSettingsTests.cs`
  - `Assets/Editor/Tests/SettingsPanelControllerTests.cs`
- Related Specs:
  - `Docs/specs/systems/SYSTEM_SPEC_AUDIO.md`
  - `Docs/specs/systems/SYSTEM_SPEC_TUTORIAL_POPUP.md`
  - `Docs/specs/systems/SYSTEM_SPEC_SAVE_GAME_PERSISTENCE.md`

## Responsibilities
- **Single Source of Truth**: Own all `PlayerPrefs` reads and writes for player preferences; no other system accesses these keys directly.
- **Validation & Safety**: Guard against invalid enum integers on read and clamp/sanitize float volume values (`NaN` falls back to default, out-of-range values clamp to `[0, 1]`) on both read and write.
- **Immediate Persistence**: Persist every setter call via `PlayerPrefs.Save()`.
- **Backwards Compatibility**: Expose exact `PlayerPrefs` key strings as `public const string` constants so existing player saves remain valid.
- **Tutorial Filtering**: Provide `ShouldDisplayTutorial(TutorialType)` so consumers do not duplicate `TutorialDisplayMode` switch logic.

## Data Model
All settings are stored in Unity `PlayerPrefs` as static properties on `Nevergreen.Data.PlayerGameSettings`:

### Tutorial Settings
- Enum `TutorialDisplayMode`: `None` (0), `Core` (1), `Extra` (2).
- `TutorialDisplayModeKey`: `"TutorialDisplayMode"` (`int`)
- `DefaultTutorialDisplayMode`: `TutorialDisplayMode.Extra`
- `TutorialDisplayMode` property:
  - **get**: Reads int with default `(int)DefaultTutorialDisplayMode`. If `!Enum.IsDefined(typeof(TutorialDisplayMode), raw)`, returns `DefaultTutorialDisplayMode`.
  - **set**: Writes `(int)value` and calls `PlayerPrefs.Save()`.
- `ShouldDisplayTutorial(TutorialType type)`:
  - `None` → `false`
  - `Core` → `type == TutorialType.Core`
  - `Extra` (default) → `true`

### Audio Settings
- `MasterVolumeKey`: `"MasterVolume"` (`float`) — `DefaultMasterVolume = 1f`
- `BgmVolumeKey`: `"BGMVolume"` (`float`) — `DefaultBgmVolume = 1f`
- `SfxVolumeKey`: `"SFXVolume"` (`float`) — `DefaultSfxVolume = 1f`
- `MasterVolume` / `BgmVolume` / `SfxVolume` properties:
  - **get**: Reads float with channel default. If `float.IsNaN(raw)`, returns default; otherwise `Mathf.Clamp01(raw)`.
  - **set**: If `float.IsNaN(value)`, stores default; otherwise `Mathf.Clamp01(value)`. Calls `PlayerPrefs.Save()`.

## Event Contracts
- No C# events or callbacks are raised by `PlayerGameSettings`.
- **Write Pattern**: UI controllers (e.g., `SettingsPanelController`) assign properties directly in response to UI events.
  - Tutorial: `SettingsPanelController.OnTutorialDisplayModeChanged(int)` writes `PlayerGameSettings.TutorialDisplayMode`.
  - Audio: `SettingsPanelController.OnMasterVolumeChanged(float)` / `OnBgmVolumeChanged(float)` / `OnSfxVolumeChanged(float)` scale the normalized slider `[0, 1]` by the channel's `Default*Volume`, write `PlayerGameSettings.MasterVolume` / `BgmVolume` / `SfxVolume`, and call `AudioManager.Instance.ApplySavedVolumes()` for real-time mixer updates. On panel open (`OnEnable`), each slider re-syncs via `SetValueWithoutNotify(volume / defaultVolume)`.
- **Read Pattern**:
  - `TutorialPopupManager` queries `PlayerGameSettings.ShouldDisplayTutorial(data.type)` before showing popups.
  - `AudioConfig` exposes read-through properties (`MasterVolume`, `BgmVolume`, `SfxVolume`) delegating to `PlayerGameSettings`.
  - `AudioManager.ApplySavedVolumes()` reads from `AudioConfig` and applies values to the `AudioMixer`.

## Timing Model
- **Update domain**: Synchronous, on-demand calls only (no `Update`, no coroutines, no MonoBehaviour lifecycle).
- **Persistence timing**: Immediate on every property setter via `PlayerPrefs.Save()`.

## Determinism
- **Required**: No. Settings control client-side presentation (audio volume and tutorial visibility) and do not affect combat simulation determinism.
- **Strategy**: N/A.

## Authority Model
- Local, single-player, client-only static utility class. No network sync or server authority.

## Performance Budget
- Reads/writes are infrequent (panel open, scene/audio initialization, popup filtering, user interaction).
- Memory: Zero persistent heap allocations; no instance state or cached copies.
- Note: Setters invoke `PlayerPrefs.Save()`, which writes synchronously to OS backing storage; future audio slider UI should avoid excessive per-frame saves if hitching is observed during continuous dragging.

## Error Handling and Recovery
- **Unset Keys**: Return documented defaults (`TutorialDisplayMode.Extra`, `1f` for all audio volumes).
- **Invalid Stored Enum (`TutorialDisplayMode`)**: Falls back to `TutorialDisplayMode.Extra` without throwing.
- **Corrupt Stored Volume (`NaN` or outside `[0, 1]`)**: `NaN` falls back to default (`1f`); out-of-range values clamp to `[0, 1]` on both read and write.
- **Note**: The `TutorialDisplayMode` setter writes `(int)value` directly without calling `Enum.IsDefined`; invalid values are corrected on read.

## Observability
- Inspected via `PlayerPrefs` keys (`"TutorialDisplayMode"`, `"MasterVolume"`, `"BGMVolume"`, `"SFXVolume"`).
- No runtime logs emitted by `PlayerGameSettings`.

## Acceptance Tests
- Automated: `PlayerGameSettingsTests` (EditMode):
  - Tutorial defaults to `Extra` when unset, round-trips all enum values, falls back to `Extra` on invalid stored ints, and matches `ShouldDisplayTutorial` truth table.
  - Audio volumes default to `1f` when unset, round-trip all channels, clamp out-of-range assigned values (`NaN` falls back to default), clamp/`NaN`-fallback corrupt stored values on read, preserve backwards-compatible key constants, and propagate through `AudioConfig` read-through properties.
- Automated: `SettingsPanelControllerTests` (EditMode) verifying UI dropdown and audio volume slider sync on open, default-relative conversion math, and writes to `PlayerGameSettings`.

## Missing Evidence
- **Scene Slider Wiring**: UI `Slider` GameObjects in `MainMenu.unity` must be created and bound to `SettingsPanelController`'s `masterVolumeSlider` / `bgmVolumeSlider` / `sfxVolumeSlider` fields and `On*VolumeChanged` callbacks in the Inspector.
- **Change Notification**: No change event exists yet; callers must explicitly re-apply settings (e.g., `AudioManager.ApplySavedVolumes()`) after writing.

## Validation
- [x] Facts match current code/content
- [x] Timing, authority, and determinism are explicit
- [x] Performance budgets are stated with units
- [x] Unknowns are explicitly labeled
- [x] Acceptance tests are defined

