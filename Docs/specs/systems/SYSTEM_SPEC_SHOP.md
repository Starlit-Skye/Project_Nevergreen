# SYSTEM_SPEC_SHOP

Owner: Gameplay Engineering
Status: active
Last verified: 2026-12-14
Verified commit: 43c162c586500a4de2fd23234d29133d89196b6f
Target build: Unity 2022.3 (Windows)

## Purpose
Provides the Shop ("Workshop") room experience where the player spends Scraps to purchase and
equip Trinkets onto active Marionette party members, and defines per-visit tier-weighted Trinket
generation without replacement.

## Scope
- In scope: Shop room activation (`ShopRoomEffectStrategy`), UI instantiation and Canvas lookup,
  per-shop Trinket pool generation and draw-without-replacement rules (`ShopUIController`), tier
  weighting and cost rolling, Scraps affordability and purchase transactions, drag-and-drop
  equipping/swapping in shop context (`TrinketSlotDropHandler`, `TrinketInventoryDropHandler`),
  and room exit/completion flow.
- Out of scope: Trinket combat effect execution and stat aggregation (see
  `Docs/specs/systems/SYSTEM_SPEC_TRINKETS.md`), Scraps earning/persistence mechanics (see
  `Docs/specs/systems/SYSTEM_SPEC_ECONOMY_RUNTIME.md`), and room selection probability rules (see
  `Docs/specs/systems/SYSTEM_SPEC_ROOM_SELECTION.md`).

## Source of Truth
- Code: `Assets/Scripts/Data/ShopRoomEffectStrategy.cs` (`Nevergreen.Data.ShopRoomEffectStrategy`)
- Code: `Assets/Scripts/UI/ShopUIController.cs` (`Nevergreen.UI.ShopUIController`)
- Code: `Assets/Scripts/UI/TrinketSlotDropHandler.cs` (`Nevergreen.UI.TrinketSlotDropHandler`)
- Code: `Assets/Scripts/UI/TrinketInventoryDropHandler.cs` (`Nevergreen.UI.TrinketInventoryDropHandler`)
- Code: `Assets/Scripts/UI/TrinketUIItem.cs` (`Nevergreen.UI.TrinketUIItem`)
- Code: `Assets/Scripts/Data/Trinkets/TrinketDatabase.cs` (`Nevergreen.Data.TrinketDatabase`)
- Code: `Assets/Scripts/Data/RunSessionManager.cs` (`Nevergreen.Data.RunSessionManager`)
- Tests: `Assets/Editor/Tests/ShopTrinketPoolTests.cs` (`Nevergreen.Tests.ShopTrinketPoolTests`)
- Design: `Docs/specs/systems/SYSTEM_SPEC_TRINKETS.md`, `Docs/specs/systems/SYSTEM_SPEC_ROOM_SELECTION.md`
- Data: `Assets/Data/RoomData/RD_Shop.asset` (`RD_Shop` / `Workshop`), `Assets/Prefabs/UI/ShopUI.prefab` (`ShopUIController` prefab)

## Responsibilities
- Instantiate `shopUiPrefab` under the active screen-space `Canvas` (preferring a canvas named
  `UICanvas`, falling back to any `ScreenSpaceOverlay` or `ScreenSpaceCamera` canvas) and
  initialize `ShopUIController` with tier weights, cost ranges, and `RunSessionManager.CurrentParty`.
- Build fresh per-visit working lists from `TrinketDatabase.CommonTrinkets` and
  `TrinketDatabase.UncommonTrinkets` (filtering out `null` entries) on each `Initialize` call so
  the underlying `TrinketDatabase` ScriptableObject is never mutated and each shop visit starts
  with a full pool.
- Populate each slot in `shopSlots` (6 slots in `Assets/Prefabs/UI/ShopUI.prefab`) via
  `ShopUIController.TryDrawTrinket`:
  - Compute effective tier weights: a tier's effective weight is `Mathf.Max(0f, weight)` when its
    working pool is non-empty, and `0f` when its working pool is empty.
  - When `totalWeight > 0f`, roll `Random.Range(0f, totalWeight)` and select Common if
    `effectiveCommonWeight > 0f && (effectiveUncommonWeight <= 0f || roll <= effectiveCommonWeight)`,
    otherwise select Uncommon.
  - When `totalWeight <= 0f` (e.g., both configured weights are `0`), fall back to `availableCommon`
    if non-empty, else `availableUncommon` if non-empty, else draw nothing.
  - Pick a uniform random index `Random.Range(0, pool.Count)` from the chosen tier's working pool
    and remove it via `pool.RemoveAt(index)` so no trinket can appear more than once in the same
    shop visit.
  - Roll item cost as `Random.Range(minCostCommon, maxCostCommon + 1)` for Common or
    `Random.Range(minCostUncommon, maxCostUncommon + 1)` for Uncommon.
  - If a trinket is drawn, instantiate `trinketUIPrefab` under `shopSlots[i]`, initialize it with
    `owner = null`, `slotIndex = i`, `isShopContext = true`, `shopController = this`, and set
    `priceTexts[i].text` to the rolled cost.
  - If both pools are exhausted before all slots are filled, leave the slot empty, set
    `priceTexts[i].text` to `"SOLD OUT"`, and record `cost = 0`.
- Render party equipment panels (`trinketEquipPanels`, auto-discovered via child
  `TrinketEquipMarionetteName` if unassigned) for all members in `activeParty`, wiring each
  `Trinket1` and `Trinket2` slot with `TrinketSlotDropHandler` (`isShopContext = true`).
- Gate shop-item equip/swap drops via `ShopUIController.CanAfford(slotIndex)` (checking
  `RunSessionManager.Scraps >= slotCosts[slotIndex]` unless already purchased or out-of-range
  `slotIndex`).
- Finalize purchases in `ShopUIController.OnItemPurchased(slotIndex)` via
  `RunSessionManager.TrySpendScraps(cost)`, mark `slotPurchased[slotIndex] = true`, and apply
  `FontStyles.Strikethrough` to `priceTexts[slotIndex]`.
- Preserve `PartyMemberInfo` equipment constraints during shop drops (no duplicate `trinketId` on
  the same marionette, cursed trinkets with `cannotBeRemoved == true` cannot be unequipped or
  swapped out).
- Complete the room when `leaveShopButton` is clicked: deactivate the shop UI GameObject and call
  `CombatUI.ShowRoomSelectionImmediately()` (or `RunSessionManager.CompleteRoom(new List<RoomData>())`
  if no `CombatUI` exists and `!RunSessionManager.RoomCompleted`).

## Data Model
- `ShopRoomEffectStrategy` (`[Serializable]` subclass of `RoomEffectStrategy`):

| Field | Type | Code Default | `RD_Shop.asset` Value | Meaning |
| --- | --- | --- | --- | --- |
| `commonTrinketWeight` | `float` | `70f` | `70` | Selection weight for Common tier trinkets |
| `uncommonTrinketWeight` | `float` | `30f` | `30` | Selection weight for Uncommon tier trinkets |
| `minCostCommon` | `int` | `15` | `15` | Minimum Scraps cost (inclusive) for Common trinkets |
| `maxCostCommon` | `int` | `30` | `20` | Maximum Scraps cost (inclusive) for Common trinkets |
| `minCostUncommon` | `int` | `40` | `40` | Minimum Scraps cost (inclusive) for Uncommon trinkets |
| `maxCostUncommon` | `int` | `70` | `60` | Maximum Scraps cost (inclusive) for Uncommon trinkets |
| `shopUiPrefab` | `GameObject` | `null` | `ShopUI.prefab` | Prefab containing `ShopUIController` |

- `ShopUIController` serialized fields:
  - `shopSlots` (`List<TrinketInventoryDropHandler>`): 6 shop display/drop slots in `ShopUI.prefab`.
  - `priceTexts` (`List<TextMeshProUGUI>`): 6 corresponding price label texts.
  - `trinketUIPrefab` (`TrinketUIItem`): Prefab instantiated for shop stock and equipped trinkets.
  - `leaveShopButton` (`UnityEngine.UI.Button`): Button triggering room completion.
  - `trinketEquipPanels` (`List<GameObject>`): Party member equipment panel containers.
- `ShopUIController` runtime state (non-persistent, scoped to one shop instance):
  - `slotCosts` (`List<int>`): Rolled Scraps price per shop slot index.
  - `slotPurchased` (`List<bool>`): Purchase state per shop slot index.
- `TrinketDatabase` pools consumed:
  - `CommonTrinkets` (`IReadOnlyList<TrinketData>`): Source pool for Common tier.
  - `UncommonTrinkets` (`IReadOnlyList<TrinketData>`): Source pool for Uncommon tier.
  - `RareTrinkets` (`IReadOnlyList<TrinketData>`): Not used by the shop.
- Persistence keys: None for shop inventory (shop stock is ephemeral per room visit). Purchased
  trinkets persist through `PartyMemberDTO.equippedTrinketIds` and remaining currency through
  `RunSessionManager.Scraps`.

## Event Contracts
- Event: `leaveShopButton.onClick` (`UnityEvent`)
- Producer: `UnityEngine.UI.Button` on `ShopUI.prefab`
- Consumers: `ShopUIController.OnLeaveShopClicked` (subscribed in `OnEnable`, unsubscribed in `OnDisable`)
- Payload schema: None

- Event: `IDropHandler.OnDrop` (`PointerEventData`)
- Producer: Unity EventSystem on `TrinketSlotDropHandler` / `TrinketInventoryDropHandler`
- Consumers: `TrinketSlotDropHandler.OnDrop` -> `ShopUIController.CanAfford`, `ShopUIController.OnItemPurchased`, `ITrinketEquipContainerUI.RefreshTrinketUI`; `TrinketInventoryDropHandler.OnDrop` -> `ITrinketEquipContainerUI.RefreshTrinketUI`
- Payload schema: `PointerEventData.pointerDrag` carrying `TrinketUIItem` (`TrinketData`, `Owner`, `SlotIndex`, `isShopContext`, `shopController`)

## Timing Model
- Update domain: Event-driven (room entry via `ShopRoomEffectStrategy.ExecuteRoomEffect`, UI
  drag/drop callbacks via Unity EventSystem, button click via UGUI). No `Update` or `FixedUpdate`
  loop runs in `ShopUIController`.
- Tick/update order: `ShopRoomEffectStrategy.ExecuteRoomEffect` runs on room activation
  (`RD_Shop.asset` `activationType: 2` / `OnCombatVictory` or room load per `RoomData`), instantiates
  `ShopUI.prefab`, and synchronously calls `ShopUIController.Initialize(...)` on the main thread.
  Room selection is deferred until `OnLeaveShopClicked` executes.
- Budget: < 1 ms for `Initialize` and < 1 ms per drop interaction (event-driven, zero per-frame cost).

## Determinism
- Required: Partial (reproducible under a fixed `UnityEngine.Random` seed).
- Strategy: Sequential slot loop (`i = 0` to `shopSlots.Count - 1`) consuming `UnityEngine.Random.Range`
  in deterministic order (tier roll -> pool index roll -> cost roll) over deterministically ordered
  copies of `TrinketDatabase` lists.
- Known exceptions: `UnityEngine.Random` is global shared state; external callers invoking
  `UnityEngine.Random` between shop visits alter subsequent shop seeds.

## Authority Model
- Single-player/offline: Local authority owned by `ShopUIController` for per-visit stock/purchase
  state and `RunSessionManager` for `Scraps`, `CurrentParty`, and room completion.
- Multiplayer: Out of scope (offline single-player architecture).

## Performance Budget
- CPU: < 1 ms per `ShopUIController.Initialize` call; 0 ms/frame idle cost.
- Memory: < 10 KB transient allocations per shop visit (2 local `List<TrinketData>` copies, 6
  `TrinketUIItem` instances, and party equip slot UI items).
- Entity scale target: 6 shop slots, up to 4 active party members with 2 trinket slots each (8 equip
  slots).

## Error Handling and Recovery
- Missing `shopUiPrefab` on `ShopRoomEffectStrategy`: Logs `Debug.LogError` and calls
  `ExecuteSilently(combatUI)` to advance room selection instead of soft-locking the run.
- Missing screen-space `Canvas` in scene: Logs `Debug.LogError` and calls `ExecuteSilently(combatUI)`.
- Missing `ShopUIController` on instantiated prefab: Logs `Debug.LogError`, destroys the instance,
  and calls `ExecuteSilently(combatUI)`.
- Null `GameDatabase.Instance` or `TrinketDatabase`: `Initialize` treats both working pools as empty
  and marks all shop slots `"SOLD OUT"` with cost `0` without throwing.
- Null entries in `TrinketDatabase` lists: Filtered out when constructing `availableCommon` and
  `availableUncommon`.
- `shopSlots.Count > priceTexts.Count`: Loop breaks at `i >= priceTexts.Count` to prevent
  `ArgumentOutOfRangeException`.
- Empty single tier during selection: Effective weight of the empty tier becomes `0f`, falling back
  bidirectionally to the other non-empty tier.
- Insufficient Scraps on drop: `TrinketSlotDropHandler.OnDrop` aborts before modifying party
  equipment or spending Scraps.
- Failed equip during swap: `TrinketSlotDropHandler.OnDrop` rolls back by re-equipping the
  displaced trinket `y` and does not call `OnItemPurchased`.

## Observability
- Metrics: None.
- Logs: `Debug.LogError` in `ShopRoomEffectStrategy.ExecuteRoomEffect` for missing prefab, missing
  canvas, or missing `ShopUIController` component.
- Traces/profilers: Standard Unity Profiler markers on UI instantiation and EventSystem drop
  callbacks.

## Acceptance Tests
- Automated: `Assets/Editor/Tests/ShopTrinketPoolTests.cs` (6 EditMode tests):
  - `Initialize_WithSufficientPool_ProducesNoDuplicateTrinkets`: Verifies 6 distinct `trinketId`
    values across 20 random seeds.
  - `Initialize_WhenPoolExhausted_MarksRemainingSlotsSoldOutWithoutDuplicates`: Verifies remaining
    slots show `"SOLD OUT"` and no trinket repeats when total pool size < slot count.
  - `Initialize_WhenCommonPoolEmpty_FallsBackToUncommonTier`: Verifies fallback to Uncommon tier and
    Uncommon cost bounds (`40..70`).
  - `Initialize_WhenUncommonPoolEmpty_FallsBackToCommonTier`: Verifies fallback to Common tier and
    Common cost bounds (`15..30`).
  - `Initialize_DoesNotMutateTrinketDatabasePools`: Verifies `TrinketDatabase.CommonTrinkets` and
    `UncommonTrinkets` remain unmodified after `Initialize`.
  - `Initialize_RespectsTierWeightsWhileBothPoolsNonEmpty`: Verifies 70/30 tier weight distribution
    over 100 seeded trials.
- Playtest: Enter `RD_Shop` ("Workshop") across multiple visits, verify all 6 slots display distinct
  trinkets with valid Scraps prices, drag a trinket onto a marionette to confirm Scraps deduction
  and price strikethrough, confirm unaffordable items cannot be equipped, and click Leave Shop to
  proceed to room selection.

## Missing Evidence
- `ShopRoomEffectStrategy` purchase transaction automated tests: No automated EditMode/PlayMode
  tests currently cover `ShopUIController.CanAfford`, `ShopUIController.OnItemPurchased`, or
  `TrinketSlotDropHandler` shop drag-and-drop purchase/swap flows.
- `ShopUI.prefab` visual layout and TMP font asset validation: Verified slot/price counts from
  `Assets/Prefabs/UI/ShopUI.prefab`; visual alignment requires Unity Editor inspection.

## Validation
- [x] Facts match current code/content
- [x] Timing, authority, and determinism are explicit
- [x] Performance budgets are stated with units
- [x] Unknowns are explicitly labeled
- [x] Acceptance tests are defined

