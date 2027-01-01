using System;
using System.Collections.Generic;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Manages the simulation lifecycle of combat characters: defeat finalization (Pile / Destroyed),
    /// formation compaction on removal, and dynamic spawning.
    /// Death animation choreography is owned by CombatPresentationDirector.
    /// </summary>
    public class CharacterLifecycleManager
    {
        public event Action<CombatCharacter> OnCharacterDefeated;
        public event Action<CombatCharacter> OnCharacterRemoved;
        public event Action<CombatCharacter> OnCharacterSpawned;

        private FormationManager _formationManager;
        private AnimationQueueProcessor _animationQueue;
        private BattleSystem _battleSystem; // To trigger CheckBattleEnd
        private bool _deferObjectDestructionToPresenter;
        private readonly Dictionary<CombatCharacter, List<CombatCharacter>> _boundSummons = new Dictionary<CombatCharacter, List<CombatCharacter>>();

        public void Initialize(
            FormationManager formationManager,
            AnimationQueueProcessor animationQueue,
            BattleSystem battleSystem,
            bool deferObjectDestructionToPresenter = false)
        {
            _formationManager = formationManager;
            _animationQueue = animationQueue;
            _battleSystem = battleSystem;
            _deferObjectDestructionToPresenter = deferObjectDestructionToPresenter;
            _boundSummons.Clear();
        }

        public void SubscribeCharacter(CombatCharacter character)
        {
            character.OnDefeated += HandleCharacterDefeated;
            character.OnStateChanged += HandleCharacterStateChanged;
        }

        public void UnsubscribeCharacter(CombatCharacter character)
        {
            character.OnDefeated -= HandleCharacterDefeated;
            character.OnStateChanged -= HandleCharacterStateChanged;
        }

        public void RegisterSpawnedCharacter(CombatCharacter character, CombatCharacter boundToSummoner = null)
        {
            if (character == null) return;

            var team = character.IsPlayerTeam ? _battleSystem.PlayerTeam : _battleSystem.EnemyTeam;
            if (!team.Contains(character))
            {
                team.Add(character);
            }

            if (boundToSummoner != null && boundToSummoner != character)
            {
                if (!_boundSummons.TryGetValue(boundToSummoner, out var summons))
                {
                    summons = new List<CombatCharacter>();
                    _boundSummons[boundToSummoner] = summons;
                }
                if (!summons.Contains(character))
                {
                    summons.Add(character);
                }
            }

            SubscribeCharacter(character);
            character.ActivateTraits(_battleSystem);

            OnCharacterSpawned?.Invoke(character);
        }

        private void HandleCharacterDefeated(CombatCharacter character, bool wasCritical)
        {
            Debug.Log($"[CharacterLifecycleManager] {character.DisplayName} has been defeated!{(wasCritical ? " (CRITICAL KILL)" : "")}");
            OnCharacterDefeated?.Invoke(character);
        }

        /// <summary>
        /// Finalizes a defeated character's transition from Dying to Pile or Destroyed.
        /// Invoked by CombatPresentationDirector after the death animation (or synchronously in headless mode).
        /// </summary>
        public void FinalizeDefeat(CombatCharacter character, bool wasCritical)
        {
            if (character == null) return;

            // Extract bound summons before state transitions: in headless/EditMode, setting
            // LifeState.Destroyed can synchronously DestroyImmediate the GameObject.
            _boundSummons.Remove(character, out var boundSummons);

            bool canFormPile = character.characterData != null && character.characterData.leavesPileOnDeath;
            string displayName = character.DisplayName;

            if (wasCritical || !canFormPile)
            {
                character.state = LifeState.Destroyed;
                Debug.Log($"[CharacterLifecycleManager] {displayName} is destroyed (no Pile formed).");
            }
            else
            {
                // Clear all previous status effects (Bleeds, Buffs, etc.) before computing Pile HP
                character.statusEffects.Clear();

                character.state = LifeState.Pile;
                character.currentHP = character.GetEffectiveStats().maxHP / 2;

                int defaultDuration = 4;
                var config = GameDatabase.Instance != null ? GameDatabase.Instance.CombatConfig : null;
                if (config != null)
                {
                    defaultDuration = config.pileDuration;
                }
                character.pileDuration = defaultDuration;

                Debug.Log($"[CharacterLifecycleManager] {character.DisplayName} has become a Pile. HP: {character.currentHP}, Duration: {character.pileDuration}");
            }

            // Defeat any bound summons AFTER the summoner's state transitions to Destroyed/Pile
            // so BattleSystem.CheckBattleEnd() does not trigger Victory before adds finish dying.
            KillBoundSummons(boundSummons);
        }

        private void KillBoundSummons(List<CombatCharacter> summons)
        {
            if (summons == null) return;

            foreach (var summon in summons)
            {
                if (summon == null || !summon.IsAlive) continue;
                summon.TakeDamage(summon.currentHP, isCritical: true);
            }
        }

        private void HandleCharacterStateChanged(CombatCharacter character, LifeState newState)
        {
            if (newState == LifeState.Destroyed)
            {
                HandleCharacterDestroyed(character);
            }
        }

        private void HandleCharacterDestroyed(CombatCharacter character)
        {
            Debug.Log($"[CharacterLifecycleManager] {character.DisplayName} has been destroyed and removed from battle.");

            var team = character.IsPlayerTeam ? _battleSystem.PlayerTeam : _battleSystem.EnemyTeam;

            // 1. Remove from team list
            team.Remove(character);

            // 2. Compact formation (handles any gap size from multi-rank characters)
            _formationManager.CompactFormation(team);

            // 3. Physical destruction is owned by CombatPresentationDirector when wired via BattleSystem
            // so Pile GameObjects and HPBars disappear after the killing animation/HP tween.
            if (!_deferObjectDestructionToPresenter)
            {
                if (_animationQueue != null && Application.isPlaying)
                {
                    _animationQueue.Enqueue(new ActionStep($"{character.DisplayName} Cleanup", () =>
                    {
                        if (character != null) UnityEngine.Object.Destroy(character.gameObject);
                    }));
                }
                else
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(character.gameObject);
                    else UnityEngine.Object.DestroyImmediate(character.gameObject);
                }
            }

            // 4. Notify external systems
            OnCharacterRemoved?.Invoke(character);

            // 5. Check battle end (in case this was the last character)
            _battleSystem.CheckBattleEnd();
        }
    }
}
