# Status Effect: Riposte

Owner: Combat Engineering Team
Status: proposed
Last verified: 2026-12-26
Target build: Unity 2022.3 + Windows

## Purpose
The Riposte status effect allows a character to automatically counter-attack any attacker who targets them with a hostile action, regardless of whether the attack hits or misses, or deals damage.

## Scope
- In scope: Counter-attack trigger conditions, standard combat calculation scaling based on status amplitude, per-character riposte animation and SFX playback, stun checks (both pre-existing and applied by the triggering attack), and prevention of circular counter-attacks.
- Out of scope: Visual rendering of status icons.

## Source of Truth
- Code: `Assets/Scripts/Combat/SkillExecutor.cs` (Riposte simulation loop), `Assets/Scripts/Combat/Effects/RiposteStatusInstance.cs` (non-stacking replacement on `OnAdded`), `Assets/Scripts/Combat/Effects/StatusInstanceFactory.cs` (`StatusType.Riposte` creation), `Assets/Scripts/Combat/StatusEffectOnSpawn.cs` (spawn-time Riposte creation), `Assets/Scripts/Combat/Presentation/CombatPresentationDirector.cs` (Riposte animation/SFX resolution & flinch interrupt choreography), `Assets/Scripts/Data/CharacterData.cs` (`riposteClip`, `riposteSFX`), `Assets/Scripts/Data/SkillData.cs` (`StatusType.Riposte`), `Assets/Scripts/Combat/Effects/StatusEffect.cs` (standard application rules).
- Data: `Assets/Scripts/Data/SkillData.cs` (`StatusType` enum contains `Riposte`), `Assets/Scripts/Data/CharacterData.cs` (`riposteClip`, `riposteSFX`).

## Inputs
- Trigger condition: Character is targeted by an attack skill (where `skill.targetScope == TargetScope.Enemies` and `skill.skillId != "riposte_counter"`).
- Target of counter-attack: The original attacker.

## State Model
States:
- `Inactive`: Character does not have the Riposte status effect.
- `Active`: Character has the Riposte status effect and will counter-attack when targeted.

Transitions:
1. `Inactive` -> `Active` when a skill executes a status effect that applies `StatusType.Riposte`.
2. `Active` -> `Active` when `StatusType.Riposte` is re-applied to a character that already has Riposte; `RiposteStatusInstance.OnAdded` removes any existing Riposte instance so the newest application replaces it (resetting `remainingDuration`, `amplitude`, and `Source`).
3. `Active` -> `Inactive` when the Riposte status duration expires (ticked down via `StatusProcessor.TickDurations` on the character's turn).

## Timing Model
- Update domain: combat action resolution.
- Trigger timing: Counter-attacks are evaluated and queued at the end of the attacker's skill execution in `SkillExecutor.Execute`, after all hits and skill effects have been fully resolved and the triggering skill's UI batch has ended.
- Animation sequencing: Riposte counter-attacks are queued sequentially in the `BattleSystem.animationQueue` after the triggering attack's animation batch completes, ensuring clear visual separation. When multiple characters trigger Riposte from a single AoE attack, their counter-attacks execute and animate sequentially in FIFO order.

## Animation & Audio
- Per-character assets: Each character defines a unique `riposteClip` (`AnimationClip`) and optional `riposteSFX` (`AudioClip`) on `CharacterData`.
- Resolution: `SkillExecutor.ExecuteRiposteCounter` snapshots `riposter.characterData.riposteClip` and `riposter.characterData.riposteSFX` into the nested counter `SkillExecutionReport`, and `CombatPresentationDirector` builds all animation, SFX, HP tween, and log steps from that report.
- Flinch interruption: When an animated Riposte triggers, `CombatPresentationDirector` starts the triggering attack and flinch fire-and-forget with a `CombatPresentationDirector.RiposteFlinchInterruptDelay` beat, and merges the triggering attack's UI batch into the first Riposte's parallel step so the Riposte animation interrupts the flinch cleanly without a `0.5s` UI gap.
- Animator state contract: Each character's Animator Controller must contain a state whose name exactly matches `riposteClip.name` and returns to Idle when finished.
- Missing clip fallback: If `riposteClip` is unassigned on the riposter's `CharacterData`, `CombatPresentationDirector` logs a `Debug.LogWarning` and skips enqueuing the user `AnimatorStep` (no generic `"Attack"` fallback or error). Counter-attack damage, target flinch, and `riposteSFX` (if assigned) still resolve normally.
- Counter miss behavior: The riposte animation and `riposteSFX` still play even when the counter-attack misses; the attacker only flinches on hit.

## Determinism
- Deterministic: Yes, the counter-attack resolves using the standard battle system and deterministic RNG seed.

## Formulas & Calculations
1. **Damage Scaling**:
   The counter-attack is executed as a dynamically generated `SkillData` instance with `skillId = "riposte_counter"`.
   ```csharp
   riposteSkill.modifier = new SkillModifier
   {
       damagePercent = amplitude / 100f // Amplitude is percentage scaling of base attack
   };
   ```
2. **Combat Calculation**:
   The counter-attack uses standard formulas from `CombatCalculator`:
   - **Hit Check**: `ResolveHit` evaluates the counter-attack's hit chance based on the counter-attacker's accuracy and the target's dodge.
   - **Damage Roll**: Uses standard attack roll (`0.8` to `1.2` multiplier of Attack stat) scaled by the skill modifier's `damagePercent`.
   - **Crit Check**: Evaluated against the counter-attacker's critical strike chance.
   - **Defense Reduction**: Reduced by the target's defense stat (unless the skill ignores defense).

## Edge Cases
- **Non-Stackable (Replace on Re-Apply)**:
  - Riposte does not stack. If Riposte is applied to a character that already has a Riposte status, `RiposteStatusInstance.OnAdded` removes any existing Riposte instance on the host (mirroring `GuardStatusInstance`).
  - As a result, only the newest Riposte remains: `remainingDuration` is reset (overwritten, not added) to the new application's duration — even if the new duration is shorter than the remaining turns — and `amplitude` and `Source` take the new application's values.
  - All skill application paths (`StatusEffect`, `SelfStatusEffect`, `AdjacentAllyStatusEffect`, `ApplyStatusToGuardianEffect`) create `RiposteStatusInstance` via `StatusInstanceFactory`, and `StatusEffectOnSpawn` constructs `RiposteStatusInstance` directly. `CombatCharacter` remains agnostic of Riposte's stacking rules.
- **Stunned State**:
  - If a character is stunned *before* the attack, the counter-attack does not trigger.
  - If the attack itself applies Stun to the character, the stun is applied during the skill's effects phase (prior to the Riposte check). The check will detect the newly applied stun (`isStunned == true`) and skip the counter-attack.
- **Dead State**:
  - If the character dies from the attack, they cannot counter-attack.
  - If the original attacker dies before the counter-attack executes (e.g. from a separate effect or another counter-attack), the counter-attack fails safely.
- **Circular Counter-Attacks**:
  - Riposte counter-attacks use a skill with `skillId = "riposte_counter"`.
  - The Riposte trigger checks `skill.skillId != "riposte_counter"`. This guarantees that a counter-attack cannot trigger a secondary counter-attack, preventing infinite loops.
- **Guarded Targets**:
  - If target A has Riposte and is guarded by B, and B has Riposte:
    - B intercepts the attack (becomes the `primaryTarget`).
    - B receives the attack, and B triggers Riposte (if B is not stunned/dead). A does not trigger Riposte, as A was not the final target of the attack.
  - If the counter-attack targets the original attacker, and that attacker is currently guarded, the counter-attack can be redirected to the guardian like a normal attack.

## Acceptance Tests
- Automated unit tests in `Assets/Editor/Tests/RiposteTests.cs`:
  - `Riposte_TriggersCounterAttack_OnAttackTargeted`: Verifies that a character with Riposte counter-attacks the attacker, applying correct damage scaling.
  - `Riposte_DoesNotTrigger_IfStunned`: Verifies that a character with Riposte does not counter-attack if they are already stunned.
  - `Riposte_DoesNotTrigger_IfStunnedByAttack`: Verifies that if the incoming attack applies Stun, the counter-attack is skipped.
  - `Riposte_SubjectToHitCritDefense`: Verifies that the counter-attack can miss/crit and is reduced by defense.
  - `Riposte_NoCircularTrigger`: Verifies that counter-attacks do not trigger further counter-attacks.
  - `Riposte_GuardRedirection`: Verifies that if a guarded ally is targeted, only the guardian triggers Riposte (if they have Riposte).
  - `Riposte_WithAssignedClipAndSfx_EnqueuesAnimatorStepAndSoundStep`: Verifies that assigned `riposteClip` and `riposteSFX` enqueue the riposter's `AnimatorStep` and `PlaySoundStep` after the triggering attack batch.
  - `Riposte_WithNoClipAssigned_LogsWarningAndSkipsUserAnimatorStep`: Verifies that an unassigned `riposteClip` logs a warning, skips the user `AnimatorStep`, and still resolves damage and target flinch.
  - `Riposte_WhenCounterMisses_StillEnqueuesRiposteAnimationAndSfx`: Verifies that riposte animation and SFX still play when the counter-attack misses.
  - `Riposte_MultipleRiposters_EnqueuesSequentialUniqueClips`: Verifies that multiple riposters triggered by an AoE enqueue their unique clips sequentially.
  - `Riposte_Reapply_DoesNotAddSecondInstance`: Verifies that re-applying Riposte replaces the previous instance, keeping count at 1 with the new duration/amplitude/source, and fires `OnStatsChanged`.
  - `Riposte_Reapply_ResetsDurationNotAdds`: Verifies that re-applying Riposte resets `remainingDuration` rather than adding to it, including when the new duration is shorter.
  - `Riposte_Reapply_CounterAttackFiresOnce`: Verifies that a character with refreshed Riposte counter-attacks once using the refreshed amplitude.
  - `Riposte_Expiry_AfterRefresh`: Verifies that Riposte ticks down from the refreshed duration and expires on schedule.
  - `Riposte_ReapplyViaStatusEffectAndSelfStatusEffect_RefreshesExistingInstance`: Verifies that `StatusEffect` and `SelfStatusEffect` both create `RiposteStatusInstance` and replace without stacking.
  - `Riposte_StatusEffectOnSpawn_AppliedTwice_DoesNotStack`: Verifies that `StatusEffectOnSpawn` creates `RiposteStatusInstance` and does not stack on re-application.
