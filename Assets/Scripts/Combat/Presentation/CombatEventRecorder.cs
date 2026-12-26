using System;
using System.Collections.Generic;
using System.Linq;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Subscribes to CombatCharacter simulation events and captures them into
    /// nested SkillExecutionReport scopes. Events fired outside any scope are
    /// emitted immediately via OnUnscopedReport so ad-hoc damage/deaths still present.
    /// Has zero dependencies on Animator, AudioClip, AnimationQueueProcessor, or UI.
    /// </summary>
    public class CombatEventRecorder
    {
        public event Action<SkillExecutionReport> OnUnscopedReport;

        private readonly Stack<SkillExecutionReport> _scopeStack = new Stack<SkillExecutionReport>();
        private readonly HashSet<CombatCharacter> _subscribedCharacters = new HashSet<CombatCharacter>();
        private readonly Dictionary<CombatCharacter, int> _lastKnownHP = new Dictionary<CombatCharacter, int>();

        public bool HasActiveScope => _scopeStack.Count > 0;
        public SkillExecutionReport CurrentReport => _scopeStack.Count > 0 ? _scopeStack.Peek() : null;

        public void SubscribeCharacter(CombatCharacter character)
        {
            if (character == null || !_subscribedCharacters.Add(character)) return;

            _lastKnownHP[character] = character.currentHP;
            character.OnDamageTaken += HandleDamageTaken;
            character.OnHealed += HandleHealed;
            character.OnStatusApplied += HandleStatusApplied;
            character.OnPeriodicEffectApplied += HandlePeriodicEffectApplied;
            character.OnStatsChanged += HandleStatsChanged;
            character.OnDefeated += HandleDefeated;
            character.OnStateChanged += HandleStateChanged;
        }

        public void UnsubscribeCharacter(CombatCharacter character)
        {
            if (character == null || !_subscribedCharacters.Remove(character)) return;

            _lastKnownHP.Remove(character);
            character.OnDamageTaken -= HandleDamageTaken;
            character.OnHealed -= HandleHealed;
            character.OnStatusApplied -= HandleStatusApplied;
            character.OnPeriodicEffectApplied -= HandlePeriodicEffectApplied;
            character.OnStatsChanged -= HandleStatsChanged;
            character.OnDefeated -= HandleDefeated;
            character.OnStateChanged -= HandleStateChanged;
        }

        public void UnsubscribeAll()
        {
            foreach (var character in _subscribedCharacters.ToList())
            {
                UnsubscribeCharacter(character);
            }
        }

        /// <summary>
        /// Updates cached HP for a character (e.g., after Pile conversion resets HP).
        /// </summary>
        public void SyncCharacterHP(CombatCharacter character)
        {
            if (character != null && _subscribedCharacters.Contains(character))
            {
                _lastKnownHP[character] = character.currentHP;
            }
        }

        public SkillExecutionReport BeginSkillScope(CombatCharacter user, SkillData skill, bool isCounter = false)
        {
            var snapshot = new SkillSnapshot(skill, isCounter);
            string label = $"{(user != null ? user.DisplayName : "Unknown")}:{snapshot.DisplayName}";
            var report = new SkillExecutionReport(user, snapshot, isSkillExecution: true, scopeLabel: label);
            _scopeStack.Push(report);
            return report;
        }

        public SkillExecutionReport BeginScope(string label, CombatCharacter actor = null)
        {
            var report = new SkillExecutionReport(actor, default, isSkillExecution: false, scopeLabel: label);
            _scopeStack.Push(report);
            return report;
        }

        public SkillExecutionReport EndScope()
        {
            if (_scopeStack.Count == 0) return null;

            var finished = _scopeStack.Pop();

            // If a counter scope finishes while a parent scope is open, attach it to the parent.
            if (finished.Skill.IsCounter && _scopeStack.Count > 0)
            {
                _scopeStack.Peek().AddCounter(finished);
            }

            return finished;
        }

        public void RecordHitResolved(
            CombatCharacter user,
            CombatCharacter originalTarget,
            CombatCharacter finalTarget,
            bool didHit,
            bool isCritical,
            int value,
            bool isHeal,
            bool isStatusSkill)
        {
            Emit(new HitResolvedEvent(user, originalTarget, finalTarget, didHit, isCritical, value, isHeal, isStatusSkill));
        }

        private void HandleDamageTaken(CombatCharacter target, int amount)
        {
            if (target == null) return;

            int hpAfter = target.currentHP;
            int hpBefore = _lastKnownHP.TryGetValue(target, out int cached) ? cached : hpAfter + amount;
            _lastKnownHP[target] = hpAfter;

            int maxHP = ResolveDisplayMaxHP(target);
            bool lethal = hpAfter <= 0;

            Emit(new DamageEvent(target, amount, hpBefore, hpAfter, maxHP, target.IsPile, lethal));
        }

        private void HandleHealed(CombatCharacter target, int amount)
        {
            if (target == null) return;

            int hpAfter = target.currentHP;
            int hpBefore = _lastKnownHP.TryGetValue(target, out int cached) ? cached : Math.Max(0, hpAfter - amount);
            _lastKnownHP[target] = hpAfter;

            int maxHP = ResolveDisplayMaxHP(target);
            Emit(new HealEvent(target, amount, hpBefore, hpAfter, maxHP));
        }

        private void HandleStatusApplied(CombatCharacter target, StatusType type, bool succeeded, StatTarget? targetStat)
        {
            if (target == null) return;
            Emit(new StatusAppliedEvent(target, type, succeeded, targetStat));
        }

        private void HandlePeriodicEffectApplied(CombatCharacter target, StatusType type, int amount)
        {
            if (target == null) return;
            Emit(new PeriodicEffectEvent(target, type, amount));
        }

        private void HandleStatsChanged(CombatCharacter target)
        {
            if (target == null) return;

            int maxHP = ResolveDisplayMaxHP(target);
            bool showIcons = target.IsAlive || target.IsDowned;
            var icons = BuildStatusIconSnapshots(target, showIcons);

            Emit(new StatsChangedEvent(target, target.currentHP, maxHP, showIcons, icons));
        }

        private void HandleDefeated(CombatCharacter target, bool wasCritical)
        {
            if (target == null) return;
            Emit(new DefeatedEvent(target, wasCritical));
        }

        private void HandleStateChanged(CombatCharacter target, LifeState newState)
        {
            if (target == null) return;
            if (newState == LifeState.Destroyed)
            {
                UnsubscribeCharacter(target);
                Emit(new CharacterDestroyedEvent(target));
            }
        }

        private void Emit(CombatEvent evt)
        {
            if (_scopeStack.Count > 0)
            {
                _scopeStack.Peek().AddEvent(evt);
            }
            else
            {
                var unscoped = new SkillExecutionReport(
                    user: null,
                    skill: default,
                    isSkillExecution: false,
                    scopeLabel: $"Unscoped:{evt.GetType().Name}",
                    isUnscoped: true);
                unscoped.AddEvent(evt);
                OnUnscopedReport?.Invoke(unscoped);
            }
        }

        public static int ResolveDisplayMaxHP(CombatCharacter target)
        {
            if (target == null || target.baseStats == null) return 0;
            int maxHP = target.GetEffectiveStats().maxHP;
            if (target.IsPile) maxHP /= 2;
            return maxHP;
        }

        public static IReadOnlyList<StatusIconSnapshot> BuildStatusIconSnapshots(CombatCharacter target, bool showIcons)
        {
            if (!showIcons || target == null)
            {
                return Array.Empty<StatusIconSnapshot>();
            }

            var snapshots = new List<StatusIconSnapshot>();
            var grouped = target.statusEffects
                .Where(s => !s.IsExpired)
                .GroupBy(s => s.type);

            foreach (var group in grouped)
            {
                snapshots.Add(new StatusIconSnapshot(group.Key, group.Count(), group.First()));
            }

            return snapshots;
        }
    }
}

