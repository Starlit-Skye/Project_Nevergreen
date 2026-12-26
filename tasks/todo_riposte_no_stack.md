# Plan: Riposte non-stackable (refresh duration on re-apply)

## Findings
- Riposte uses the generic path: `StatusEffect.Apply` -> `StatusInstanceFactory.Create` (default `StatusEffectInstance`) -> `CombatCharacter.AddStatus` (appends unconditionally).
- Today duplicate Riposte instances accumulate. `SkillExecutor` (~L240) reads only `FirstOrDefault(Riposte && !IsExpired)`, so extras are invisible in combat. The oldest instance wins, so a re-apply never extends the effective duration. Duplicates also clutter status icons/tooltips (`StatusTooltipDisplay` ~L211).
- Guard is NOT a good template for the mechanism. It uses a dedicated `GuardStatusInstance` that removes the old instance in `OnAdded`, because it has relationship logic (GuardedTarget, mutual exclusivity). Riposte has no such logic.
- Stun is the better precedent: one type-check in `CombatCharacter.AddStatus` (`HasActiveStatus`). The difference is that Stun ignores the new application, while Riposte must refresh the existing one.
- From Guard, only the "one instance per owner, newest wins" idea and the spec/test documentation style are worth reusing.

## Design decision
Centralize in `CombatCharacter.AddStatus`, next to the Stun rule. No `RiposteStatusInstance`, and no edits to each effect class (`StatusEffect`, `SelfStatusEffect`, `AdjacentAllyStatusEffect`, `ApplyStatusToGuardianEffect` all funnel through `AddStatus`).

When `status.type == Riposte` and an active Riposte exists:
1. Do not add the new instance.
2. Set the existing instance's `remainingDuration` to the new instance's duration (reset, not add).
3. Invoke `OnStatsChanged` so icons/tooltips refresh.
4. Return `true` (application succeeded as a refresh). Callers fire `TriggerStatusApplied` from their own `applied` flag, so no "failed" event is raised (unlike ignored Stun).

## Steps
- [x] 1. Confirm `StatusEffectInstance` fields (`remainingDuration`, `amplitude`, `IsExpired`) and that they are settable.
- [x] 2. Add the Riposte refresh branch in `CombatCharacter.AddStatus` before `statusEffects.Add`.
- [x] 3. Decide amplitude on refresh (open question 1) and apply it. (Confirmed: update `amplitude` to new value; shorter duration also overwrites remaining duration.)
- [x] 4. Tests in `Assets/Editor/Tests/RiposteTests.cs`:
  - `Riposte_Reapply_DoesNotAddSecondInstance`
  - `Riposte_Reapply_ResetsDurationNotAdds` (e.g. 2 -> tick to 1 -> reapply 2 => 2, not 3/4; shorter duration overwrites longer)
  - `Riposte_Reapply_CounterAttackFiresOnce`
  - `Riposte_Expiry_AfterRefresh`
  - `Riposte_ReapplyViaStatusEffectAndSelfStatusEffect_RefreshesExistingInstance`
- [x] 5. Specs:
  - `MECHANIC_SPEC_STATUS_RIPOSTE.md`: add transition `Active -> Active` (re-apply refreshes duration), a "Riposte does not stack" Edge Case, new tests, `CombatCharacter.AddStatus` in Source of Truth, bump `Last verified`.
  - `MECHANIC_SPEC_COMBAT_CORE.md`: add an Edge Case bullet next to the Stun/Guard non-stacking notes.
- [x] 6. Run EditMode tests (`RiposteTests`, `GuardTests`, `StunTests`, `BuffDebuffTests`, `StatusIconTests`, bleed-on-attack tests) and check the console.

## Review
- Refactored to **Option A** (`RiposteStatusInstance` subclass mirroring `GuardStatusInstance`) so `CombatCharacter` remains completely agnostic of Riposte's stacking rules.
- Created `Assets/Scripts/Combat/Effects/RiposteStatusInstance.cs`, wired `StatusInstanceFactory.Create` and `StatusEffectOnSpawn.ApplyTo`, and migrated all remaining raw `new StatusEffectInstance(StatusType.Riposte, ...)` sites across `RiposteTests`, `BuffDebuffTests`, `CombatPresentationDirectorTests`, `FlightTests`, and `StatusIconTests` (verified zero raw Riposte constructions remain in `Assets/`).
- Updated `MECHANIC_SPEC_STATUS_RIPOSTE.md` and `MECHANIC_SPEC_COMBAT_CORE.md`.
- `RiposteTests`: 17/17 passed (including `StatusEffectOnSpawn` non-stacking test); `StatusInstanceFactoryTests`: added `Create_Riposte_CreatesRiposteInstance`.
- Full EditMode suite: 921/923 passed; all combat/status/UI-icon tests pass (the 2 failures are pre-existing and unrelated in `SettingsPanelControllerTests`).

## Open questions
1. On refresh, should amplitude also take the new value? Recommended: yes, so a stronger riposte isn't blocked by a weaker one. The literal alternative is to keep the old amplitude and reset only duration.
2. A shorter new duration still overwrites a longer remaining one ("reset"). Confirm.

## Risks
- Existing tests that apply Riposte twice may assume stacking; check `RiposteTests.cs` and `StatusIconTests.cs`.
- `BleedOnAttack` is a separate status type and unaffected, but run its tests.

