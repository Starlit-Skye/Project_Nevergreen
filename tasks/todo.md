# Task: Transfer Equipped Trinkets on Marionette Replacement

## Checklist
- [x] **1. Implement Trinket Transfer in `MarionetteSelectionController`**
  - [x] Add `TransferEquippedTrinkets(PartyMemberInfo from, PartyMemberInfo to)` copying removable trinkets (`!trinket.cannotBeRemoved`) slot-by-slot into a new list (leaving `null` for empty/cursed slots) and calling `PartyMemberStatCalculator.ClampCurrentHP(to)`
  - [x] Invoke `TransferEquippedTrinkets` in `OnConfirmClicked()` when replacing an existing party member
  - [x] Update class summary comment
- [x] **2. Add EditMode Unit Tests in `MarionetteSelectionControllerTests`**
  - [x] Transfer all removable trinkets (`[A, B]` -> `[A, B]`)
  - [x] Preserve slot layout with null gap (`[null, B]` -> `[null, B]`)
  - [x] Exclude cursed trinkets (`[cursedA, normalB]` -> `[null, normalB]`)
  - [x] Outgoing with only cursed trinkets leaves no active trinkets on replacement
  - [x] Transferred list is an independent `List<TrinketData>` instance
  - [x] Replacing member with no trinkets leaves replacement with no trinkets
  - [x] Filling empty slot adds replacement without trinkets
- [x] **3. Update System Specifications**
  - [x] `Docs/specs/systems/SYSTEM_SPEC_TRINKETS.md`
  - [x] `Docs/specs/systems/SYSTEM_SPEC_MARIONETTE_GENERATION.md`
  - [x] `Docs/specs/systems/SYSTEM_SPEC_MARIONETTE_TEMPLATE.md`
- [x] **4. Verification**
  - [x] Refresh Unity AssetDatabase and check console logs for errors/warnings
  - [x] Run `MarionetteSelectionControllerTests` and `TrinketTests` (EditMode)
  - [x] Document results in Review section below

## Review
- **Implementation**: Added `MarionetteSelectionController.TransferEquippedTrinkets(PartyMemberInfo from, PartyMemberInfo to)` called inside `OnConfirmClicked()` when replacing an existing party slot (`_selectedPartyMemberIndex < party.Count`). It builds a new slot-preserving `List<TrinketData>` containing only non-null, non-cursed (`!trinket.cannotBeRemoved`) trinkets (leaving `null` in empty/cursed slots), assigns it to the replacement, and calls `PartyMemberStatCalculator.ClampCurrentHP(to)`. Empty-slot additions, Skip, and Cecilia guards are unaffected.
- **Verification**:
  - `assets-refresh` compiled cleanly with zero errors or warnings in modified files.
  - `MarionetteSelectionControllerTests` (EditMode): **13 / 13 passed** (`0` failed), including 7 new trinket-transfer tests.
  - `TrinketTests` (EditMode): **20 / 20 passed** (`0` failed).
