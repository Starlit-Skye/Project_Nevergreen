# Marionette Template System

Owner: Gameplay Engineering Team
Status: active
Last verified: 2026-06-21
Verified commit: 45e55deb5bc7a5783c252a40f7b4d3cafde13e18
Target build: Unity 6000.3.9f1 Standalone Windows

## Purpose
Define the baseline data model and runtime state management for player-controlled marionette units during a run session.

## Scope
- In scope: Runtime party member attributes (`PartyMemberInfo`), character levels, skill slot assignment, trait management (Perfections and Imperfections), health persistence across room boundaries, and capacity limits.
- Out of scope: The procedural generation logic (handled by `MarionetteGenerator`), and UI layout of the character sheet.

## Source of Truth
- Code: `Assets/Scripts/Data/PartyMemberInfo.cs` (`Nevergreen.Data.PartyMemberInfo`), `Assets/Scripts/Data/CharacterData.cs` (`Nevergreen.Data.CharacterData`), `Assets/Scripts/Combat/PartyMemberStatCalculator.cs` (`Nevergreen.Combat.PartyMemberStatCalculator`)
- Tests: `Assets/Editor/Tests/TraitTests.cs` (verifying trait capacity limits and uniqueness logic within `PartyMemberInfo`), `Assets/Editor/Tests/PartyMemberStatCalculatorTests.cs` (verifying out-of-combat effective stat resolution and HP clamping), `Assets/Editor/Tests/SaveManagerTests.cs` (verifying marionette serialization).
- Design: https://docs.google.com/document/d/1DN-fIr9PG38hDRrMWJ5NrbWfTY-V7gf5Dz2cwSw3qUo/edit?tab=t.0 (sections: Marionettes, Marionette Classes, Stats, Skills)
- Data: `Assets/Data/Characters/`
- Issue/ADR: None.

## Responsibilities
- Store runtime progression and state details for individual player units in `PartyMemberInfo`.
- Reference a static `CharacterData` template defining baseline visual assets and growth properties.
- Track persistent health using `currentHP` (active state) and `preCombatHP` (state at start of combat to guard against save manipulation).
- Provide capacity-guarded trait slots using `TryAddTrait` and `RemoveTrait` methods.
- Enforce unique trait constraints (by ID) and capacity limits configured globally in `GlobalConfig` (e.g. `maxPerfections` and `maxImperfections`).
- Expose out-of-combat effective stats (all 12 stats modified by active Perfections, Imperfections, and equipped Trinkets, with Defense/Dodge caps) via `PartyMemberStatCalculator.GetEffectiveStats` and `GetEffectiveMaxHP` alongside raw level stat lookup via `CharacterData.GetStatsForLevel`.
- Automatically clamp `currentHP` to effective `maxHP` (resetting to `null` when at or above effective `maxHP`) via `PartyMemberStatCalculator.ClampCurrentHP` whenever traits or trinkets are added, equipped, removed, or unequipped.
- Invariant: Base stats configured in `StatBlockData` must be non-negative (`[Min(0)]` / `[Range(0, 300)]`). Both in and out of combat, all runtime effective stats are floored at 0 (and `maxHP` floored at 1); see [MECHANIC_SPEC_STATUS_BUFF_DEBUFF](../mechanics/MECHANIC_SPEC_STATUS_BUFF_DEBUFF.md).

## Data Model
- Entity/component/object:
  - `PartyMemberInfo` (Serializable C# class): Runtime state container.
    - `character` (`CharacterData`): Static baseline template reference.
    - `currentLevel` (`int`): Runtime character level state (defaults to 1).
    - `equippedSkills` (`List<SkillData>`): Current equipped skill list (up to 4).
    - `currentHP` (`int?`): Runtime health state (null represents full health).
    - `preCombatHP` (`int?`): Health state when entering the current room.
    - `perfections` (`List<TraitData>`): List of active perfection traits.
    - `imperfections` (`List<TraitData>`): List of active imperfection traits.
    - `equippedTrinkets` (`List<TrinketData>`): Slot-based list of equipped trinkets (up to 2 active; empty slots may contain `null`).
- Persistence keys: Save DTO structures serialize marionette configurations into unique string identifiers and integers (`characterId`, `level`, `equippedSkillIds`, `perfectionIds`, `imperfectionIds`) to restore state on continue.

## Event Contracts
- Event: Trait addition query
  - Producer: Trait selection UI, room reward strategy, or level-up upgrade.
  - Consumers: `PartyMemberInfo.TryAddTrait()`, `PartyMemberInfo.CanAddTrait()`
  - Payload schema: Trait instance reference; returns boolean indicating success.
- Event: Level-up trait acquisition
  - Producer: `PartyManagementPanelController.OnUpgradeClicked()`
  - Consumers: `MarionetteGenerator.TryGrantLevelUpTrait()`
  - Payload schema: Rolls 50/50 Perfection/Imperfection, checks capacity (`IsTraitFull`) with fallback to other type, filters candidates by exclusion rules (`CanAddTrait`), and randomly grants an eligible trait.

## Timing Model
- Update domain: Main thread.
- Tick/update order: Initialized during run startup, updated when picking rewards or upgrading levels in party management, updated when taking damage in combat, serialized on auto-save cycles.
- Budget: Under 0.1ms per operation.

## Determinism
- Required: Yes.
- Strategy: Trait slots and capacity calculations rely on static rules defined in global configurations.
- Known exceptions: None.

## Authority Model
- Single-player/offline: Local client authority.
- Multiplayer: Unknown.

## Performance Budget
- CPU: Under 0.05ms per operation.
- Memory: Under 1KB per unit instance.
- Entity scale target: Up to 4 active party members.

## Error Handling and Recovery
- Limit Exceeded: If trait lists are at capacity, `TryAddTrait` returns `false` safely, ignoring the addition.
- Duplicate Traits: Uniqueness checks prevent adding a trait with an identical `traitId` to the active lists.
- Opposite Conflicts: Mutual exclusion rules prevent opposite traits from co-existing.

## Observability
- Metrics: None.
- Logs: Logs granted trait name and type upon successful level-up.
- Traces/profilers: None.

## Acceptance Tests
- Automated:
  - `TraitTests.cs`:
    - Tests verifying `PartyMemberInfo.TryAddTrait` checks uniqueness of IDs, opposite-trait exclusions, and prevents exceeding limits.
  - `MarionetteGeneratorTests.cs`:
    - Tests verifying `TryGrantLevelUpTrait` rolls 50/50, swaps on full capacity, respects candidate exclusions, and returns null when both slots or candidates are exhausted.
    - Tests verifying `GenerateMarionetteFromTemplate` grants baseline traits plus additional level-up traits when generated at levels higher than 1.
  - `PartyManagementPanelTests.cs`:
    - Tests verifying `OnUpgradeClicked` deducts parts, increments level, and grants a trait from `GameDatabase.Instance.TraitDatabase`.
- Playtest:
  1. In the main menu skill selection or reward screens, try equipping traits to a marionette.
  2. Verify that duplicate traits are blocked and trait count is capped.
  3. In Party Management, upgrade a Marionette and verify that either a Perfection or an Imperfection is granted and displayed immediately.

## Missing Evidence
- None.

## Validation
- [x] Facts match current code/content
- [x] Timing, authority, and determinism are explicit
- [x] Performance budgets are stated with units
- [x] Unknowns are explicitly labeled
- [x] Acceptance tests are defined
