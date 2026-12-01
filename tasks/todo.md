# Task: Full Effective Stat Reading & Out-of-Combat / In-Combat Refactor

## Checklist
- [x] **1. Core Stat Calculation & HP Clamping**
  - [x] Extract `CombatCharacter.ApplyStatModifiers` and fix full-HP (`currentHP == null`) initialization in `CombatCharacter.Initialize`
  - [x] Add `PartyMemberStatCalculator.GetEffectiveStats` and `ClampCurrentHP`, and delegate `GetEffectiveMaxHP`
  - [x] Call `PartyMemberStatCalculator.ClampCurrentHP` in `PartyMemberInfo` (`TryEquipTrinket`, `TryUnequipTrinket`, `TryAddTrait`, `RemoveTrait`)
- [x] **2. Out-of-Combat Room Mechanics, UI Panels & Debug Utility**
  - [x] `MarionetteHealChoiceController.cs` (effective Max HP + defensive display clamp)
  - [x] `SafeRoomController.cs` (effective Max HP)
  - [x] `MuralRoomController.cs` (effective Max HP)
  - [x] `RubblesEventController.cs` (effective Max HP)
  - [x] `RerollPerfectionsRoomController.cs` (defensive display clamp + `ClampCurrentHP`)
  - [x] `PartyManagementPanelController.cs` (full 12 effective stats)
  - [x] `MarionetteSelectionController.cs` (full 12 effective stats)
  - [x] `RandomProcedureRoomController.cs` (full 12 effective stats)
  - [x] `EditorDebugUtility.cs` (effective Max HP)
- [x] **3. In-Combat Max-HP Mechanics Migration**
  - [x] `BattleSystem.cs` (Life Link revive)
  - [x] `CharacterLifecycleManager.cs` (Pile creation HP after clearing statuses)
  - [x] `SelfDamageEffect.cs` (percentage Max HP self-damage)
  - [x] `SelfDamageOnAttackTrinketStrategy.cs` (percentage Max HP self-damage trinket)
  - [x] `HealthCondition.cs` (AI HP% condition)
- [x] **4. Specification Update**
  - [x] Update `Docs/specs/systems/SYSTEM_SPEC_MARIONETTE_TEMPLATE.md`
- [x] **5. Unit Tests**
  - [x] Extend `PartyMemberStatCalculatorTests.cs` (all 12 stats, caps, clamping, FirstRound, combat parity, full-HP combat entry)
  - [x] Add/update out-of-combat controller tests (`PartyManagementPanelTests`, `MarionetteSelectionControllerTests`, `RandomProcedureRoomControllerTests`, `SafeRoomControllerTests`, `RoomEffectTests`, `MuralRoomControllerTests`, `RubblesEventControllerTests`)
  - [x] Add/update in-combat tests (Life Link, Pile Creation, Self-Damage skill & trinket, `HealthCondition`)
- [x] **6. Verification**
  - [x] Refresh assets, check console logs for compilation errors, and run all relevant EditMode test suites

## Review
- **Single Source of Truth**: Extracted `CombatCharacter.ApplyStatModifiers` so both `CombatCharacter.GetEffectiveStats()` and `PartyMemberStatCalculator.GetEffectiveStats()` share identical 12-stat rounding, floor clamping (`maxHP >= 1`, others `>= 0`), and `CombatConfig` Defense/Dodge cap enforcement while leaving raw stat access (`CharacterData.GetStatsForLevel`, `CombatCharacter.baseStats`) intact.
- **Full-HP & Clamping Consistency**: Fixed `CombatCharacter.Initialize` so full-HP (`currentHP == null`) player units spawn at effective `maxHP` after traits/trinkets activate, wired `PartyMemberStatCalculator.ClampCurrentHP` into `PartyMemberInfo` trait/trinket mutation methods, and added defensive `Mathf.Min` clamping in out-of-combat HP UIs.
- **Verification**: Full Unity EditMode test suite passed (`824 / 824` passed, `0` failed).
