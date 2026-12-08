# Task: Unique Trinkets per Shop Visit

## Checklist
- [x] **1. Update `ShopUIController` trinket selection**
  - [x] Build per-shop local working copies of `db.CommonTrinkets` and `db.UncommonTrinkets` (skipping nulls) in `ShopUIController.Initialize`
  - [x] Extract `TryDrawTrinket(...)` using effective tier weights (`0` when a tier's working pool is empty), bidirectional tier fallback, and `RemoveAt` so each trinket appears at most once per shop visit
  - [x] Preserve existing `"SOLD OUT"` display when both pools are exhausted
- [x] **2. Add EditMode Unit Tests in `ShopTrinketPoolTests`**
  - [x] No duplicate trinkets across 6 slots over 20 seeds
  - [x] Remaining slots display `"SOLD OUT"` without duplicates when pools are exhausted
  - [x] Fallback from empty common pool to uncommon tier (with uncommon costs)
  - [x] Fallback from empty uncommon pool to common tier (with common costs)
  - [x] `TrinketDatabase` pools are not mutated
  - [x] Tier weight distribution respected while both pools are non-empty
- [x] **3. Update System Specification**
  - [x] `Docs/specs/systems/SYSTEM_SPEC_TRINKETS.md`
- [x] **4. Verification**
  - [x] Refresh Unity AssetDatabase and verify clean compilation
  - [x] Run `ShopTrinketPoolTests` and `TrinketTests` (EditMode)
  - [x] Document results in Review section below

## Review
- **Implementation**: Updated `ShopUIController.Initialize` to copy non-null entries from `TrinketDatabase.CommonTrinkets` and `TrinketDatabase.UncommonTrinkets` into local working lists per shop visit, and added `private static bool TryDrawTrinket(...)` which applies tier weights across non-empty pools, falls back bidirectionally when a tier is exhausted, and removes each selected trinket via `RemoveAt`. Exhausted shops keep the existing `"SOLD OUT"` behavior. `ShopRoomEffectStrategy.cs` and `ShopUI.prefab` required no changes.
- **Verification**:
  - `assets-refresh` compiled cleanly with zero script errors.
  - `ShopTrinketPoolTests` (EditMode): **6 / 6 passed** (`0` failed).
  - `TrinketTests` (EditMode): **20 / 20 passed** (`0` failed).
