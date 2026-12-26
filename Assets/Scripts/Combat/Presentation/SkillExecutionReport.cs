using System.Collections.Generic;
using System.Linq;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Immutable presentation report produced by a single combat action scope
    /// (a skill execution, a periodic DoT/HoT phase, or an unscoped combat event).
    /// Contains ordered timeline events and nested counter-attack reports (e.g. Riposte).
    /// </summary>
    public sealed class SkillExecutionReport
    {
        public CombatCharacter User { get; }
        public SkillSnapshot Skill { get; }
        public bool IsSkillExecution { get; }
        public bool IsUnscoped { get; }
        public string ScopeLabel { get; }

        private readonly List<CombatEvent> _events = new List<CombatEvent>();
        private readonly List<SkillExecutionReport> _counters = new List<SkillExecutionReport>();

        public IReadOnlyList<CombatEvent> Events => _events;
        public IReadOnlyList<SkillExecutionReport> Counters => _counters;

        public bool HasAnimatedRiposte => _counters.Any(c => c.Skill.IsCounter && c.Skill.AnimationClip != null);

        public SkillExecutionReport(CombatCharacter user, SkillSnapshot skill, bool isSkillExecution, string scopeLabel, bool isUnscoped = false)
        {
            User = user;
            Skill = skill;
            IsSkillExecution = isSkillExecution;
            ScopeLabel = scopeLabel;
            IsUnscoped = isUnscoped;
        }

        internal void AddEvent(CombatEvent evt)
        {
            if (evt == null) return;

            // Coalesce consecutive StatsChangedEvent entries for the same target
            if (evt is StatsChangedEvent && _events.Count > 0 && _events[_events.Count - 1] is StatsChangedEvent prev && prev.Target == evt.Target)
            {
                _events[_events.Count - 1] = evt;
                return;
            }

            _events.Add(evt);
        }

        internal void AddCounter(SkillExecutionReport counterReport)
        {
            if (counterReport != null)
            {
                _counters.Add(counterReport);
            }
        }

        /// <summary>
        /// Collects all defeats from this report and all nested counter reports in order.
        /// </summary>
        public List<DefeatedEvent> CollectAllDefeats()
        {
            var result = new List<DefeatedEvent>();
            CollectDefeatsRecursive(result);
            return result;
        }

        /// <summary>
        /// Collects all character destruction events (e.g., Pile -> Destroyed) across this report and nested counters.
        /// </summary>
        public List<CharacterDestroyedEvent> CollectAllDestroyed()
        {
            var result = new List<CharacterDestroyedEvent>();
            CollectDestroyedRecursive(result);
            return result;
        }

        private void CollectDefeatsRecursive(List<DefeatedEvent> targetList)
        {
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i] is DefeatedEvent defeated)
                {
                    targetList.Add(defeated);
                }
            }

            for (int i = 0; i < _counters.Count; i++)
            {
                _counters[i].CollectDefeatsRecursive(targetList);
            }
        }

        private void CollectDestroyedRecursive(List<CharacterDestroyedEvent> targetList)
        {
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i] is CharacterDestroyedEvent destroyed)
                {
                    targetList.Add(destroyed);
                }
            }

            for (int i = 0; i < _counters.Count; i++)
            {
                _counters[i].CollectDestroyedRecursive(targetList);
            }
        }
    }
}

