using System.Collections.Generic;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Reusable combat controller that executes one or more configured auto actions
    /// at battle start, round start, or round end as free extra actions.
    /// Attach to the same GameObject as CombatCharacter.
    /// </summary>
    public class AutoActionController : MonoBehaviour
    {
        [Header("Auto Actions")]
        [Tooltip("Ordered list of auto actions. Entries sharing a trigger execute in list order.")]
        public List<AutoActionEntry> autoActions = new List<AutoActionEntry>();

        private CombatCharacter _self;
        private BattleSystem _battleSystem;

        private void Awake()
        {
            _self = GetComponent<CombatCharacter>();

            for (int i = 0; i < autoActions.Count; i++)
            {
                if (autoActions[i] != null && autoActions[i].skill == null)
                {
                    Debug.LogWarning($"[AutoActionController] Entry {i} on '{name}' has no skill assigned.");
                }
            }

            _battleSystem = FindFirstObjectByType<BattleSystem>();
            if (_battleSystem == null)
            {
                Debug.LogError("[AutoActionController] BattleSystem not found in scene.");
                return;
            }

            _battleSystem.OnBattleStarted += HandleBattleStarted;
            _battleSystem.OnRoundStarted += HandleRoundStarted;
            _battleSystem.OnRoundEnded += HandleRoundEnded;
        }

        private void OnDestroy()
        {
            if (_battleSystem != null)
            {
                _battleSystem.OnBattleStarted -= HandleBattleStarted;
                _battleSystem.OnRoundStarted -= HandleRoundStarted;
                _battleSystem.OnRoundEnded -= HandleRoundEnded;
            }
        }

        /// <summary>
        /// Pure scheduling predicate for round-based triggers (RoundStart / RoundEnd).
        /// </summary>
        public static bool ShouldFire(AutoActionEntry entry, int roundNumber)
        {
            if (entry == null) return false;
            if (entry.trigger == AutoActionTrigger.BattleStart) return false;
            if (entry.roundInterval <= 0) return false;
            if (roundNumber < entry.startRound) return false;

            return (roundNumber - entry.startRound) % entry.roundInterval == 0;
        }

        // ==========================================
        // Event Handlers
        // ==========================================

        private void HandleBattleStarted()
        {
            if (_self == null || !_self.IsAlive) return;

            var matching = new List<AutoActionEntry>();
            for (int i = 0; i < autoActions.Count; i++)
            {
                var entry = autoActions[i];
                if (entry != null && entry.trigger == AutoActionTrigger.BattleStart)
                {
                    matching.Add(entry);
                }
            }

            ExecuteEntries(matching, "Battle Started");
        }

        private void HandleRoundStarted(int roundNumber)
        {
            if (_self == null || !_self.IsAlive) return;

            var matching = new List<AutoActionEntry>();
            for (int i = 0; i < autoActions.Count; i++)
            {
                var entry = autoActions[i];
                if (entry != null && entry.trigger == AutoActionTrigger.RoundStart && ShouldFire(entry, roundNumber))
                {
                    matching.Add(entry);
                }
            }

            ExecuteEntries(matching, $"Round {roundNumber} Start");
        }

        private void HandleRoundEnded(int roundNumber)
        {
            if (_self == null || !_self.IsAlive) return;

            var matching = new List<AutoActionEntry>();
            for (int i = 0; i < autoActions.Count; i++)
            {
                var entry = autoActions[i];
                if (entry != null && entry.trigger == AutoActionTrigger.RoundEnd && ShouldFire(entry, roundNumber))
                {
                    matching.Add(entry);
                }
            }

            ExecuteEntries(matching, $"Round {roundNumber} End");
        }

        private void ExecuteEntries(List<AutoActionEntry> entries, string phaseLabel)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (_self == null || !_self.IsAlive)
                {
                    break;
                }

                ExecuteEntry(entries[i], phaseLabel);
            }
        }

        private void ExecuteEntry(AutoActionEntry entry, string phaseLabel)
        {
            if (entry == null || entry.skill == null || _battleSystem == null || _self == null) return;

            var validPool = _battleSystem.GetValidTargets(_self, entry.skill);
            if (validPool.Count > 0)
            {
                var primaryTarget = validPool[0];
                var targets = _battleSystem.GetAOETargets(entry.skill, primaryTarget);
                Debug.Log($"[AutoActionController] {phaseLabel}: Executing '{entry.skill.displayName}'");
                _battleSystem.QueueEnemySkill(_self, entry.skill, targets);
            }
            else
            {
                Debug.Log($"[AutoActionController] {phaseLabel}: Auto Action '{entry.skill.displayName}' skipped (No valid targets found).");
            }
        }
    }
}

