# Status Effect: Move

Owner: Combat Engineering Team
Status: active
Last verified: 2026-12-23
Verified commit: HEAD
Target build: Unity 2022.3 + Windows

## Purpose
The Move status effect allows characters to disrupt enemy formations or reposition allies by
displacing them across combat ranks. This is a tactical utility used to pull vulnerable
targets forward or push dangerous front-line threats to less effective positions.

## Scope
- In scope: Instantaneous rank displacement, resistance calculations, formation shifting,
  rank clamping based on team size, and immediate status expiration.
- Out of scope: Visual UI indicators (arrows/icons), specific skill animations, or post-move
  AI pathfinding.

## Source of Truth
- Code: `Assets/Scripts/Data/SkillData.cs` (`StatusType.Move`), `Assets/Scripts/Combat/CombatCharacter.cs` (`rank`), `Assets/Scripts/Combat/BattleSystem.cs` (`ExecuteMoveAndShift`, `BeginFormationVisualCapture`, `EndFormationVisualCapture`), `Assets/Scripts/Combat/FormationManager.cs` (`ExecuteMoveAndShift`, `BeginVisualCapture`, `EndVisualCapture`), `Assets/Scripts/Combat/SkillExecutor.cs` (`Execute`), `Assets/Scripts/Combat/Effects/MoveStatusInstance.cs`, `Assets/Scripts/Combat/Effects/ShuffleStatusInstance.cs`, `Assets/Scripts/Combat/Effects/StatusEffect.cs`
- Design: [Google Doc](https://docs.google.com/document/d/1DN-fIr9PG38hDRrMWJ5NrbWfTY-V7gf5Dz2cwSw3qUo/edit?usp=sharing)
- Pile Mechanic: `Docs/specs/mechanics/MECHANIC_SPEC_PILE.md`
- Data: `StatTarget.MoveResist` and `StatusType.Move` enums in `Assets/Scripts/Data/SkillData.cs`.

## Inputs
- Input action: Skill execution containing a `Move` status effect or manual player "Move" action.
- Input conditions: Target must be a character in a valid rank (1 to `team.Count`).

## State Model
States:
- `Stationary`: Default state where the character occupies a specific rank.
- `Displacing`: Transient state during rank reordering and visual tweening.

Transitions:
1. `Stationary` -> `Displacing` when a Move status is applied.
2. `Displacing` -> `Stationary` once logical rank is updated and visual tween completes.

## Timing Model
- Update domain: combat tick (per action).
- Tick rate: Instantaneous (logical).
- Duration: 0 (configured in `MoveStatusInstance`).
- Lifecycle:
  - Triggered in `MoveStatusInstance.OnAdded` (and `ShuffleStatusInstance.OnAdded` for Shuffle).
  - Immediately calls `BattleSystem.ExecuteMoveAndShift`, updating `character.rank` immediately.
  - Immediately calls `host.RemoveStatus(this)` to ensure it never persists in the character's status list.
- Visual timing:
  - During `SkillExecutor.Execute`, formation visuals are captured (`BeginFormationVisualCapture` / `EndFormationVisualCapture`) across the entire effect loop and flushed once into the skill's `_UI_Batch`, playing after `skillAnimParallel` completes.
  - Each affected character receives at most one `DOTweenStep` (`DOMoveX`, `0.5s`) targeting their final rank X; characters that end up back at their starting X emit no tween.
  - Outside a skill execution (e.g., manual Move action, summon, God Eye), `ExecuteMoveAndShift` enqueues its `ParallelStep` immediately.

## Determinism
- Deterministic across clients: Yes (rank indices are discrete integers 1-4).
- Sources of nondeterminism: RNG during resistance check.
- Mitigation: Seeded RNG in `SkillContext`.

## Formulas
```txt
# Application Success Check
FinalChance = SkillApplicationChance - TargetMoveResistance

# Target Rank Calculation
RawTargetRank = CurrentRank + Amplitude
ClampedTargetRank = clamp(RawTargetRank, 1, team.Count)

# Rank Shifting (Forward: Pull)
If ClampedTargetRank < CurrentRank:
    Characters in [ClampedTargetRank, CurrentRank - 1] shift back (+1 rank)

# Rank Shifting (Backward: Push)
If ClampedTargetRank > CurrentRank:
    Characters in [CurrentRank + 1, ClampedTargetRank] shift forward (-1 rank)
```

## Tuning Variables
| Variable | Default | Min | Max | Unit | Source |
| --- | --- | --- | --- | --- | --- |
| `Move Amplitude` | 1 | -3 | 3 | ranks | SkillData (Amplitude) |
| `Move Resistance` | Variable | 0 | 500 | % | CombatStats (MoveResist) |
| `Pile Move Resist`| 300 | 300 | 300 | % | CombatConfig/GDD |

## Edge Cases
- **Team-Size Clamping**: Characters cannot be moved to a rank higher than the current number of
  active members on their team (max 4). For example, in a 3-member team, a push of amplitude 5
  will clamp the target to Rank 3.
- **Compact Formation**: The system maintains a compact formation by shifting other characters
  to fill gaps. There are never "empty" ranks between Rank 1 and Rank `team.Count`.
- **Corpse (Pile) Movement**: Corpses (see [Pile Mechanic](MECHANIC_SPEC_PILE.md)) are included in the team count for rank calculation and
  occupy rank space, but they have high Move Resistance (300%).
- **Position Anchoring**: `BattleSystem` captures the X-coordinates of all characters (alive and
  dead) before shifting to ensure smooth transitions between valid rank positions.
- **Multi-Target & Multi-Hit Coalescing**: When a single skill execution applies `Move` or `Shuffle`
  multiple times (AoE or multi-hit), logical rank updates still resolve sequentially per hit/target,
  but visual tweens are deferred and coalesced so each character gets at most one `DOMoveX` tween to
  their final rank X (and none if they return to their starting rank).

## Failure Modes
- **Invalid BattleSystem**: If `BattleSystem.Instance` is null during application (e.g., in some
  test environments), the move logic is bypassed to prevent crashes.

## Event Hooks
- Event: `CombatCharacter.OnStatsChanged`, Trigger: When rank changes.
- Event: `BattleSystem.OnActionResolved`, Trigger: After move completes.

## Acceptance Tests
- Automated: `Assets/Editor/Tests/MoveTests.cs`
  - `ShiftRank_MoveStatusInstance_DisplacesOtherCharacters`: Verify push/displacement logic.
  - `NegativeAmplitude_MovesForward_DisplacesCorrectly`: Verify pull logic.
  - `ResistanceCheck_SubtractsMoveResist_AndFailsIfBelowChance`: Verify 300% resist behavior.
  - `InstantExpiration_MoveStatusExpiresImmediately`: Verify status removal.
  - `Clamping_DoesNotExceedMaxRanks` / `Clamping_DoesNotExceedMinRanks`: Verify clamping to valid ranks.
  - `BugReproduction_SmallTeam_LargeAmplitude`: Verify correct shifting in small teams.
  - `Capture_AoEMove_EmitsSingleTweenPerMovedCharacter`: Verify AoE Move emits one tween per displaced character to final rank X.
  - `Capture_MultiHitSameCharacter_EmitsSingleTweenToFinalRank`: Verify repeated moves on one character emit one tween to final rank X.
  - `Capture_MovedAwayAndBack_EmitsNoTween`: Verify round-trip displacement emits no tween.
  - `Capture_AoEShuffle_EmitsAtMostOneTweenPerCharacterToFinalRank`: Verify AoE Shuffle coalesces tweens to final rank X.
  - `Capture_ExceptionDuringSkill_RestoresNonCapturingState`: Verify capture/batch state resets on exception.

## Validation
- [x] Facts match current code/content
- [x] Timing and determinism assumptions are explicit
- [x] Tuning variables map to actual data/config
- [x] Unknowns are explicitly labeled
- [x] Acceptance tests are defined
- [x] Links and paths resolve
