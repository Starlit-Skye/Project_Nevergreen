using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Controller for the Screeching Corvus elite enemy.
    /// Handles start-of-battle and periodic auto-action executions (e.g., Take Flight)
    /// as a free extra action, modeled after GodEyeController's ultimate auto-action.
    /// Attach to the same GameObject as CombatCharacter and AIBrain.
    /// </summary>
    public class ScreechingCorvusController : MonoBehaviour
    {
        [Header("Auto Action")]
        [Tooltip("Skill executed automatically at the start of battle and every N rounds.")]
        public SkillData autoActionSkill;

        [Tooltip("Interval (in rounds) to execute the auto action again. E.g., 3 means it executes on rounds 1 (start), 4, 7, 10...")]
        public int autoActionRoundInterval = 3;

        [Tooltip("Whether to execute the auto action immediately at the start of battle.")]
        public bool executeOnBattleStart = true;

        private CombatCharacter _self;
        private BattleSystem _battleSystem;

        private void Awake()
        {
            _self = GetComponent<CombatCharacter>();

            _battleSystem = FindFirstObjectByType<BattleSystem>();
            if (_battleSystem == null)
            {
                Debug.LogError("[ScreechingCorvusController] BattleSystem not found in scene.");
                return;
            }

            _battleSystem.OnBattleStarted += HandleBattleStarted;
            _battleSystem.OnRoundStarted += HandleRoundStarted;
        }

        private void OnDestroy()
        {
            if (_battleSystem != null)
            {
                _battleSystem.OnBattleStarted -= HandleBattleStarted;
                _battleSystem.OnRoundStarted -= HandleRoundStarted;
            }
        }

        // ==========================================
        // Auto Actions
        // ==========================================

        private void HandleBattleStarted()
        {
            if (_self == null || !_self.IsAlive || !executeOnBattleStart) return;

            Debug.Log("[ScreechingCorvusController] Battle Started: Executing Auto Action");
            ExecuteAutoAction();
        }

        private void HandleRoundStarted(int roundNumber)
        {
            if (_self == null || !_self.IsAlive) return;
            if (autoActionRoundInterval <= 0) return;

            // Execute every 'autoActionRoundInterval' rounds (e.g. 4, 7, 10...)
            // Skip round 1 because it's handled by HandleBattleStarted
            if (roundNumber > 1 && (roundNumber - 1) % autoActionRoundInterval == 0)
            {
                Debug.Log($"[ScreechingCorvusController] Round {roundNumber}: Executing Periodic Auto Action");
                ExecuteAutoAction();
            }
        }

        private void ExecuteAutoAction()
        {
            if (autoActionSkill == null || _battleSystem == null || _self == null) return;

            var validPool = _battleSystem.GetValidTargets(_self, autoActionSkill);
            if (validPool.Count > 0)
            {
                var primaryTarget = validPool[0];
                var targets = _battleSystem.GetAOETargets(autoActionSkill, primaryTarget);
                _battleSystem.QueueEnemySkill(_self, autoActionSkill, targets);
            }
            else
            {
                Debug.Log("[ScreechingCorvusController] Auto Action skipped: No valid targets found.");
            }
        }
    }
}

