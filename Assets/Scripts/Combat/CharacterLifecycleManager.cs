using System;
using System.Collections.Generic;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Manages the lifecycle of combat characters, including death, pile conversion, destruction, and dynamic spawning.
    /// </summary>
    public class CharacterLifecycleManager
    {
        public event Action<CombatCharacter> OnCharacterDefeated;
        public event Action<CombatCharacter> OnCharacterRemoved;
        public event Action<CombatCharacter> OnCharacterSpawned;

        private FormationManager _formationManager;
        private AnimationQueueProcessor _animationQueue;
        private BattleSystem _battleSystem; // To trigger CheckBattleEnd

        private ParallelStep _pendingDeathStep;
        private List<(CombatCharacter character, bool wasCritical)> _pendingFinalizers;

        public void Initialize(FormationManager formationManager, AnimationQueueProcessor animationQueue, BattleSystem battleSystem)
        {
            if (_animationQueue != null)
            {
                _animationQueue.OnBatchEnded -= FlushPendingDeaths;
                _animationQueue.OnSafeguardTriggered -= HandleSafeguardTriggered;
            }

            _formationManager = formationManager;
            _animationQueue = animationQueue;
            _battleSystem = battleSystem;
            _pendingDeathStep = null;
            _pendingFinalizers = null;

            if (_animationQueue != null)
            {
                _animationQueue.OnBatchEnded += FlushPendingDeaths;
                _animationQueue.OnSafeguardTriggered += HandleSafeguardTriggered;
            }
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

        public void RegisterSpawnedCharacter(CombatCharacter character)
        {
            if (character == null) return;

            var team = character.IsPlayerTeam ? _battleSystem.PlayerTeam : _battleSystem.EnemyTeam;
            if (!team.Contains(character))
            {
                team.Add(character);
            }

            SubscribeCharacter(character);
            character.ActivateTraits(_battleSystem);

            OnCharacterSpawned?.Invoke(character);
        }

        private void HandleCharacterDefeated(CombatCharacter character, bool wasCritical)
        {
            Debug.Log($"[CharacterLifecycleManager] {character.DisplayName} has been defeated!{(wasCritical ? " (CRITICAL KILL)" : "")}");

            if (_animationQueue != null && Application.isPlaying)
            {
                EnqueueDeathParallel(character, wasCritical);
            }
            else
            {
                FinalizeCharacterDefeat(character, wasCritical);
            }

            OnCharacterDefeated?.Invoke(character);
        }

        private void EnqueueDeathParallel(CombatCharacter character, bool wasCritical)
        {
            if (_animationQueue.IsBatching)
            {
                if (_pendingDeathStep == null)
                {
                    _pendingDeathStep = new ParallelStep("Deaths Parallel");
                    _pendingFinalizers = new List<(CombatCharacter, bool)>();
                }

                AddCharacterDeathSteps(_pendingDeathStep, character);
                _pendingFinalizers.Add((character, wasCritical));
                return;
            }

            if (_pendingDeathStep != null && !_pendingDeathStep.HasStarted && _pendingFinalizers != null)
            {
                AddCharacterDeathSteps(_pendingDeathStep, character);
                _pendingFinalizers.Add((character, wasCritical));
                return;
            }

            _pendingDeathStep = new ParallelStep("Deaths Parallel");
            _pendingFinalizers = new List<(CombatCharacter, bool)>();

            AddCharacterDeathSteps(_pendingDeathStep, character);
            _pendingFinalizers.Add((character, wasCritical));

            var finalizers = _pendingFinalizers;
            _animationQueue.Enqueue(_pendingDeathStep);
            _animationQueue.Enqueue(new ActionStep("Finalize Deaths", () =>
            {
                foreach (var (c, crit) in finalizers)
                {
                    FinalizeCharacterDefeat(c, crit);
                }
            }));
        }

        private void AddCharacterDeathSteps(ParallelStep deathParallel, CombatCharacter character)
        {
            if (character.animator != null)
            {
                deathParallel.AddStep(new AnimatorStep($"{character.DisplayName} Die", character.animator, "Die", 1.5f));
            }

            if (character.characterData != null && character.characterData.deathSFX != null)
            {
                deathParallel.AddStep(new PlaySoundStep(character.characterData.deathSFX));
            }
        }

        private void FlushPendingDeaths()
        {
            if (_pendingDeathStep == null && _pendingFinalizers == null) return;

            var deathStep = _pendingDeathStep;
            var finalizers = _pendingFinalizers;
            _pendingDeathStep = null;
            _pendingFinalizers = null;

            if (deathStep != null && deathStep.HasSteps)
            {
                _animationQueue.Enqueue(deathStep);
            }

            if (finalizers != null && finalizers.Count > 0)
            {
                _animationQueue.Enqueue(new ActionStep("Finalize Deaths", () =>
                {
                    foreach (var (c, crit) in finalizers)
                    {
                        FinalizeCharacterDefeat(c, crit);
                    }
                }));
            }
        }

        private void HandleSafeguardTriggered(SafeguardType type, AnimationQueueState state)
        {
            _pendingDeathStep = null;
            _pendingFinalizers = null;
        }

        private void FinalizeCharacterDefeat(CombatCharacter character, bool wasCritical)
        {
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

            // 3. Enqueue physical destruction (after small delay for any lingering effects/animations)
            if (_animationQueue != null && Application.isPlaying)
            {
                _animationQueue.Enqueue(new ActionStep($"{character.DisplayName} Cleanup", () =>
                {
                    UnityEngine.Object.Destroy(character.gameObject);
                }));
            }
            else
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(character.gameObject);
                else UnityEngine.Object.DestroyImmediate(character.gameObject);
            }

            // 4. Notify external systems
            OnCharacterRemoved?.Invoke(character);

            // 5. Check battle end (in case this was the last character)
            _battleSystem.CheckBattleEnd();
        }
    }
}
