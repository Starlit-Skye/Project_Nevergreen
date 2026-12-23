using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DG.Tweening;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Manages combat formation logic, character positioning, and rank compaction.
    /// </summary>
    public class FormationManager
    {
        public float playerBaseX = -3f;
        public float playerSpacingX = -2f;
        public float enemyBaseX = 3f;
        public float enemySpacingX = 2f;

        private AnimationQueueProcessor _animationQueue;
        private int _visualCaptureDepth;
        private readonly Dictionary<CombatCharacter, float> _capturedStartX = new Dictionary<CombatCharacter, float>();
        private readonly HashSet<CombatCharacter> _capturedMovers = new HashSet<CombatCharacter>();

        public bool IsCapturingVisuals => _visualCaptureDepth > 0;

        public void Initialize(AnimationQueueProcessor animationQueue)
        {
            _animationQueue = animationQueue;
        }

        public void BeginVisualCapture()
        {
            _visualCaptureDepth++;
        }

        public void EndVisualCapture()
        {
            if (_visualCaptureDepth <= 0) return;

            _visualCaptureDepth--;
            if (_visualCaptureDepth > 0) return;

            FlushCapturedVisuals();
        }

        private void FlushCapturedVisuals()
        {
            if (_capturedStartX.Count == 0 || _animationQueue == null)
            {
                _capturedStartX.Clear();
                _capturedMovers.Clear();
                return;
            }

            ParallelStep moveParallel = new ParallelStep("Formation MoveAndShift");
            float moveDuration = 0.5f;

            foreach (var kvp in _capturedStartX)
            {
                CombatCharacter character = kvp.Key;
                float startX = kvp.Value;

                if (character == null) continue;

                float finalX = GetXPositionForCharacter(character);
                if (Mathf.Approximately(startX, finalX)) continue;

                var tween = ShortcutExtensions.DOMoveX(character.transform, finalX, moveDuration);
                string stepName = _capturedMovers.Contains(character)
                    ? $"Move_{character.DisplayName}"
                    : $"Shift_{character.DisplayName}";
                moveParallel.AddStep(new DOTweenStep(stepName, tween, moveDuration));
            }

            _capturedStartX.Clear();
            _capturedMovers.Clear();

            if (moveParallel.HasSteps)
            {
                _animationQueue.Enqueue(moveParallel);
            }
        }

        public void ExecuteMoveAndShift(CombatCharacter mover, int targetRank, List<CombatCharacter> team, bool playMoveAnimation = false)
        {
            if (mover == null || !team.Contains(mover)) return; // Guard against dead/removed characters shifting formation

            // Calculate max usable rank accounting for all character sizes
            int totalSlotsUsed = 0;
            foreach (var c in team)
            {
                int s = (c.characterData != null) ? c.characterData.size : 1;
                totalSlotsUsed += s;
            }
            int maxAnchorRank = Mathf.Max(1, totalSlotsUsed - ((mover.characterData != null) ? mover.characterData.size : 1) + 1);
            targetRank = Mathf.Clamp(targetRank, 1, maxAnchorRank);

            int startRank = mover.rank;
            if (startRank == targetRank) return;

            // 1. Build ordered list by current rank (excluding mover)
            var ordered = team.Where(c => c != mover).OrderBy(c => c.rank).ToList();

            // 2. Find insertion index: where the mover's target rank fits relative to existing anchors
            int insertIndex = 0;
            bool movingForward = targetRank < startRank;

            if (movingForward)
            {
                // Moving forward: insert before characters at or after target rank
                for (int i = 0; i < ordered.Count; i++)
                {
                    if (ordered[i].rank >= targetRank) { insertIndex = i; break; }
                    insertIndex = i + 1;
                }
            }
            else
            {
                // Moving backward: insert after characters before target rank
                insertIndex = ordered.Count; // default: end
                for (int i = 0; i < ordered.Count; i++)
                {
                    if (ordered[i].rank >= targetRank)
                    {
                        insertIndex = i + 1;
                        break;
                    }
                }
            }

            insertIndex = Mathf.Clamp(insertIndex, 0, ordered.Count);
            ordered.Insert(insertIndex, mover);

            // 3. Reassign anchor ranks via compaction
            bool capturing = IsCapturingVisuals;
            ParallelStep moveParallel = capturing ? null : new ParallelStep($"{mover.DisplayName} MoveAndShift");
            float moveDuration = 0.5f;

            int nextRank = 1;
            foreach (var character in ordered)
            {
                int charSize = (character.characterData != null) ? character.characterData.size : 1;
                int oldRank = character.rank;
                float oldX = capturing ? GetXPositionForCharacter(character) : 0f;
                character.rank = nextRank;

                if (oldRank != nextRank)
                {
                    if (capturing)
                    {
                        if (!_capturedStartX.ContainsKey(character))
                        {
                            _capturedStartX[character] = oldX;
                        }
                        if (character == mover)
                        {
                            _capturedMovers.Add(character);
                        }
                    }
                    else
                    {
                        float targetX = GetXPositionForCharacter(character);
                        var tween = ShortcutExtensions.DOMoveX(character.transform, targetX, moveDuration);
                        moveParallel.AddStep(new DOTweenStep(
                            character == mover ? $"Move_{character.DisplayName}" : $"Shift_{character.DisplayName}",
                            tween, moveDuration));

                        if (playMoveAnimation && character == mover)
                        {
                            string moveStateName = movingForward ? mover.MoveForwardStateName : mover.MoveBackwardStateName;
                            float moveClipDuration = movingForward ? mover.MoveForwardClipDuration : mover.MoveBackwardClipDuration;

                            if (mover.animator != null && !string.IsNullOrEmpty(moveStateName))
                            {
                                moveParallel.AddStep(new AnimatorStep(
                                    $"Move_{character.DisplayName}_anim",
                                    mover.animator,
                                    moveStateName,
                                    moveClipDuration));
                            }
                            else if (string.IsNullOrEmpty(moveStateName))
                            {
                                string directionLabel = movingForward ? "forward" : "backward";
                                Debug.LogWarning($"[FormationManager] {mover.DisplayName} has no move {directionLabel} AnimationClip assigned. Playing tween only.");
                            }
                        }
                    }
                }

                nextRank += charSize;
            }

            if (!capturing && _animationQueue != null)
            {
                _animationQueue.Enqueue(moveParallel);
            }
            Debug.Log($"[FormationManager] {mover.DisplayName} moved to rank {mover.rank}. Formation recompacted.");
        }

        public void CompactFormation(List<CombatCharacter> team)
        {
            if (team.Count == 0) return;

            // Sort by current rank to preserve relative ordering
            var sorted = team.OrderBy(c => c.rank).ToList();

            bool capturing = IsCapturingVisuals;
            ParallelStep shiftParallel = capturing ? null : new ParallelStep("Formation Compact");
            float shiftDuration = 0.4f;
            bool anyShifted = false;

            int nextRank = 1;
            foreach (var character in sorted)
            {
                int charSize = (character.characterData != null) ? character.characterData.size : 1;

                if (character.rank != nextRank)
                {
                    float oldX = capturing ? GetXPositionForCharacter(character) : 0f;
                    character.rank = nextRank;

                    if (capturing)
                    {
                        if (!_capturedStartX.ContainsKey(character))
                        {
                            _capturedStartX[character] = oldX;
                        }
                    }
                    else
                    {
                        float targetX = GetXPositionForCharacter(character);
                        var tween = ShortcutExtensions.DOMoveX(character.transform, targetX, shiftDuration);
                        shiftParallel.AddStep(new DOTweenStep($"Shift_{character.DisplayName}", tween, shiftDuration));
                        anyShifted = true;
                    }
                }

                nextRank += charSize;
            }

            if (!capturing && anyShifted && _animationQueue != null)
            {
                _animationQueue.Enqueue(shiftParallel);
            }
        }

        public float GetXPositionForRank(Team team, int rank)
        {
            if (team == Team.Player)
            {
                return playerBaseX + (rank - 1) * playerSpacingX;
            }
            else
            {
                return enemyBaseX + (rank - 1) * enemySpacingX;
            }
        }

        public float GetXPositionForCharacter(CombatCharacter character)
        {
            var occupiedRanks = character.OccupiedRanks;
            if (occupiedRanks.Count <= 1)
            {
                return GetXPositionForRank(character.team, character.rank);
            }

            float sum = 0f;
            foreach (int r in occupiedRanks)
            {
                sum += GetXPositionForRank(character.team, r);
            }
            return sum / occupiedRanks.Count;
        }
    }
}
