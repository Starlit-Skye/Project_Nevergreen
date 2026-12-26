using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Nevergreen.Data;
using UnityEngine;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Identifies which follow-up animation (if any) interrupts a target's flinch animation.
    /// </summary>
    public enum FlinchInterrupter
    {
        None,
        Riposte,
        Death
    }

    /// <summary>
    /// Central presentation coordinator for combat skills, periodic effects, HP/status UI,
    /// combat logs, and character death animations.
    /// Reads immutable SkillExecutionReports and owns all AnimationQueueProcessor step choreography.
    /// </summary>
    public class CombatPresentationDirector : ICombatPresenter
    {
        /// <summary>
        /// Brief hit-reaction beat (seconds) before a Riposte animation interrupts the riposter's flinch.
        /// </summary>
        public const float RiposteFlinchInterruptDelay = 1.2f;

        private const float DefaultHPTweenDuration = 0.5f;
        private const float DefaultDeathAnimDuration = 1.5f;

        private AnimationQueueProcessor _animationQueue;
        private Action<CombatCharacter, bool> _finalizeDefeat;
        private Action<CombatCharacter> _onDefeatFinalized;
        private ICombatPresentationView _view;
        private bool _deferDeathFinalization;

        // Tracks an unstarted unscoped death parallel step so same-frame unscoped deaths merge cleanly.
        private ParallelStep _pendingUnscopedDeathStep;
        private List<DefeatedEvent> _pendingUnscopedFinalizers;

        public void Initialize(
            AnimationQueueProcessor animationQueue,
            Action<CombatCharacter, bool> finalizeDefeat,
            Action<CombatCharacter> onDefeatFinalized = null,
            bool? deferDeathFinalization = null)
        {
            if (_animationQueue != null)
            {
                _animationQueue.OnSafeguardTriggered -= HandleSafeguardTriggered;
            }

            _animationQueue = animationQueue;
            _finalizeDefeat = finalizeDefeat;
            _onDefeatFinalized = onDefeatFinalized;
            _deferDeathFinalization = deferDeathFinalization ?? Application.isPlaying;
            _pendingUnscopedDeathStep = null;
            _pendingUnscopedFinalizers = null;

            if (_animationQueue != null)
            {
                _animationQueue.OnSafeguardTriggered += HandleSafeguardTriggered;
            }
        }

        public void SetView(ICombatPresentationView view)
        {
            _view = view;
        }

        public void Present(SkillExecutionReport report, Action onUiBatchOpen = null)
        {
            if (report == null)
            {
                onUiBatchOpen?.Invoke();
                return;
            }

            if (_animationQueue == null)
            {
                onUiBatchOpen?.Invoke();
                FinalizeDefeatsImmediately(report.CollectAllDefeats());
                DestroyCharactersImmediately(report.CollectAllDestroyed());
                return;
            }

            if (report.IsUnscoped)
            {
                PresentUnscopedReport(report);
                onUiBatchOpen?.Invoke();
                return;
            }

            if (!report.IsSkillExecution)
            {
                PresentNonSkillScope(report, onUiBatchOpen);
                return;
            }

            PresentSkillTree(report, onUiBatchOpen);
        }

        /// <summary>
        /// Single choreography rule deciding whether a target's flinch is interrupted by a follow-up.
        /// Extend here (e.g. returning FlinchInterrupter.Death for lethal outcomes) to add new interrupts.
        /// </summary>
        public FlinchInterrupter ResolveFlinchInterrupter(CombatCharacter target, SkillExecutionReport report)
        {
            if (target == null || report == null) return FlinchInterrupter.None;

            if (report.Counters.Any(c => c.User == target && c.Skill.IsCounter && c.Skill.AnimationClip != null))
            {
                return FlinchInterrupter.Riposte;
            }

            return FlinchInterrupter.None;
        }

        private void PresentSkillTree(SkillExecutionReport rootReport, Action onUiBatchOpen)
        {
            PresentSkillReport(rootReport, extraParallelStep: null, onUiBatchOpen: onUiBatchOpen);

            var allDefeats = rootReport.CollectAllDefeats();
            PresentScopedDefeats(allDefeats);

            var allDestroyed = rootReport.CollectAllDestroyed();
            PresentDestroyedCharacters(allDestroyed);
        }

        private void PresentSkillReport(SkillExecutionReport report, IAnimationStep extraParallelStep, Action onUiBatchOpen)
        {
            var user = report.User;
            var skill = report.Skill;
            bool hasAnimatedRiposte = report.HasAnimatedRiposte;

            var skillAnimParallel = new ParallelStep($"{(user != null ? user.DisplayName : "Unknown")}:{skill.DisplayName}");

            if (skill.Sfx != null)
            {
                skillAnimParallel.AddStep(new PlaySoundStep(skill.Sfx));
            }

            if (extraParallelStep != null)
            {
                skillAnimParallel.AddStep(extraParallelStep);
            }

            AddFlinchSteps(skillAnimParallel, report, hasAnimatedRiposte);
            AddUserSkillAnimationStep(skillAnimParallel, report, hasAnimatedRiposte);

            _animationQueue.Enqueue(skillAnimParallel);

            string uiBatchName = $"{(user != null ? user.DisplayName : "Unknown")}:{skill.DisplayName}_UI_Batch";

            ParallelStep deferredUiBatch = null;
            Action deferredFormationFlush = null;

            if (hasAnimatedRiposte)
            {
                // Merge parent's UI batch into Counter 0's parallel step so Riposte interrupts
                // the flinch immediately without a 0.5s UI delay.
                deferredUiBatch = BuildUiParallelStep(uiBatchName, report);
                deferredFormationFlush = onUiBatchOpen;
            }
            else
            {
                _animationQueue.BeginBatch(uiBatchName);
                EnqueueUiSteps(report);
                onUiBatchOpen?.Invoke();
                _animationQueue.EndBatch();
            }

            for (int i = 0; i < report.Counters.Count; i++)
            {
                PresentSkillReport(
                    report.Counters[i],
                    extraParallelStep: i == 0 ? deferredUiBatch : null,
                    onUiBatchOpen: i == 0 ? deferredFormationFlush : null);
            }
        }

        private void AddFlinchSteps(ParallelStep skillAnimParallel, SkillExecutionReport report, bool hasAnimatedRiposte)
        {
            for (int i = 0; i < report.Events.Count; i++)
            {
                if (!(report.Events[i] is HitResolvedEvent hit)) continue;

                bool isSameTeamStatus = hit.IsStatusSkill && hit.User != null && hit.Target != null && hit.User.team == hit.Target.team;
                if (!hit.DidHit || hit.IsHeal || isSameTeamStatus) continue;

                var finalTarget = hit.Target;
                if (finalTarget != null && finalTarget.animator != null)
                {
                    FlinchInterrupter interrupter = ResolveFlinchInterrupter(finalTarget, report);
                    if (interrupter != FlinchInterrupter.None || hasAnimatedRiposte)
                    {
                        var targetAnim = finalTarget.animator;
                        string flinchState = finalTarget.TakeDamageStateName;
                        skillAnimParallel.AddStep(new ActionStep($"hit_interruptible_{finalTarget.DisplayName}", () =>
                        {
                            if (targetAnim != null) targetAnim.Play(flinchState, 0, 0f);
                        }));
                        skillAnimParallel.AddStep(new WaitTimerStep($"hit_beat_{finalTarget.DisplayName}", RiposteFlinchInterruptDelay));
                    }
                    else
                    {
                        skillAnimParallel.AddStep(new AnimatorStep(
                            $"hit_{finalTarget.DisplayName}",
                            finalTarget.animator,
                            finalTarget.TakeDamageStateName,
                            finalTarget.TakeDamageClipDuration));
                    }
                }

                // Guarded original target also flinches if intercepted
                var originalTarget = hit.OriginalTarget;
                if (originalTarget != null && originalTarget != finalTarget && originalTarget.animator != null)
                {
                    if (hasAnimatedRiposte)
                    {
                        var origAnim = originalTarget.animator;
                        string origFlinchState = originalTarget.TakeDamageStateName;
                        skillAnimParallel.AddStep(new ActionStep($"guard_flinch_interruptible_{originalTarget.DisplayName}", () =>
                        {
                            if (origAnim != null) origAnim.Play(origFlinchState, 0, 0f);
                        }));
                    }
                    else
                    {
                        skillAnimParallel.AddStep(new AnimatorStep(
                            $"guard_flinch_{originalTarget.DisplayName}",
                            originalTarget.animator,
                            originalTarget.TakeDamageStateName,
                            originalTarget.TakeDamageClipDuration));
                    }
                }
            }
        }

        private void AddUserSkillAnimationStep(ParallelStep skillAnimParallel, SkillExecutionReport report, bool hasAnimatedRiposte)
        {
            var user = report.User;
            var skill = report.Skill;
            string userName = user != null ? user.DisplayName : "Unknown";

            if (skill.IsCounter && skill.AnimationClip == null)
            {
                Debug.LogWarning($"[CombatPresentationDirector] {userName} has no riposte AnimationClip assigned. Skipping riposte animation.");
                return;
            }

            if (user != null && user.animator != null)
            {
                string stateName;
                float duration = 1.0f;

                if (skill.AnimationClip != null)
                {
                    stateName = skill.AnimationClip.name;
                    if (skill.AnimationClip.length > 0f)
                    {
                        duration = skill.AnimationClip.length;
                    }
                }
                else
                {
                    Debug.LogError($"[CombatPresentationDirector] Skill '{skill.DisplayName}' ({skill.SkillId}) has no AnimationClip assigned on {userName}! Falling back to generic animation.");
                    stateName = (skill.TargetScope == TargetScope.Self || skill.TargetScope == TargetScope.Allies)
                        ? "Cast"
                        : "Attack";
                }

                if (hasAnimatedRiposte)
                {
                    var userAnim = user.animator;
                    skillAnimParallel.AddStep(new ActionStep($"{userName}:{skill.DisplayName}_act_interruptible", () =>
                    {
                        if (userAnim != null) userAnim.Play(stateName, 0, 0f);
                    }));
                    skillAnimParallel.AddStep(new WaitTimerStep($"{userName}:{skill.DisplayName}_riposte_beat", RiposteFlinchInterruptDelay));
                }
                else
                {
                    skillAnimParallel.AddStep(new AnimatorStep($"{userName}:{skill.DisplayName}_act", user.animator, stateName, duration));
                }
            }
            else if (!hasAnimatedRiposte)
            {
                skillAnimParallel.AddStep(new WaitTimerStep($"{userName}:{skill.DisplayName}_wait", 1.0f));
            }
            else
            {
                skillAnimParallel.AddStep(new WaitTimerStep($"{userName}:{skill.DisplayName}_riposte_beat", RiposteFlinchInterruptDelay));
            }
        }

        private void PresentNonSkillScope(SkillExecutionReport report, Action onUiBatchOpen)
        {
            if (report.Events.Count == 0)
            {
                onUiBatchOpen?.Invoke();
                return;
            }

            var uiSteps = BuildUiStepList(report);
            if (uiSteps.Count > 0 || onUiBatchOpen != null)
            {
                _animationQueue.BeginBatch(report.ScopeLabel);
                for (int i = 0; i < uiSteps.Count; i++)
                {
                    _animationQueue.Enqueue(uiSteps[i]);
                }
                onUiBatchOpen?.Invoke();
                _animationQueue.EndBatch();
            }

            PresentScopedDefeats(report.CollectAllDefeats());
            PresentDestroyedCharacters(report.CollectAllDestroyed());
        }

        private void PresentUnscopedReport(SkillExecutionReport report)
        {
            var uiSteps = BuildUiStepList(report);
            for (int i = 0; i < uiSteps.Count; i++)
            {
                _animationQueue.Enqueue(uiSteps[i]);
            }

            var defeats = report.CollectAllDefeats();
            for (int i = 0; i < defeats.Count; i++)
            {
                PresentUnscopedDefeat(defeats[i]);
            }

            var destroyed = report.CollectAllDestroyed();
            PresentDestroyedCharacters(destroyed);
        }

        private ParallelStep BuildUiParallelStep(string name, SkillExecutionReport report)
        {
            var parallel = new ParallelStep(name);
            var steps = BuildUiStepList(report);
            for (int i = 0; i < steps.Count; i++)
            {
                parallel.AddStep(steps[i]);
            }
            return parallel;
        }

        private void EnqueueUiSteps(SkillExecutionReport report)
        {
            var steps = BuildUiStepList(report);
            for (int i = 0; i < steps.Count; i++)
            {
                _animationQueue.Enqueue(steps[i]);
            }
        }

        private List<IAnimationStep> BuildUiStepList(SkillExecutionReport report)
        {
            var steps = new List<IAnimationStep>();
            if (_view == null) return steps;

            HashSet<CombatCharacter> targetsWithHPTween = null;
            for (int i = 0; i < report.Events.Count; i++)
            {
                if (report.Events[i] is DamageEvent || report.Events[i] is HealEvent)
                {
                    if (targetsWithHPTween == null) targetsWithHPTween = new HashSet<CombatCharacter>();
                    targetsWithHPTween.Add(report.Events[i].Target);
                }
            }

            for (int i = 0; i < report.Events.Count; i++)
            {
                var evt = report.Events[i];
                switch (evt)
                {
                    case DamageEvent dmg:
                    {
                        var step = BuildHPUpdateStep(dmg.Target, dmg.HpAfter, dmg.MaxHP);
                        if (step != null) steps.Add(step);
                        break;
                    }
                    case HealEvent heal:
                    {
                        var step = BuildHPUpdateStep(heal.Target, heal.HpAfter, heal.MaxHP);
                        if (step != null) steps.Add(step);
                        break;
                    }
                    case StatsChangedEvent stats:
                    {
                        var bar = _view.HealthBarFor(stats.Target);
                        if (bar != null)
                        {
                            var icons = stats.Icons;
                            bool showIcons = stats.ShowIcons;
                            bool syncHp = targetsWithHPTween == null || !targetsWithHPTween.Contains(stats.Target);
                            int hp = stats.CurrentHP;
                            int maxHp = stats.MaxHP;
                            steps.Add(new ActionStep($"UI Icons {stats.Target.DisplayName}", () =>
                            {
                                bar.SetStatusIcons(icons, showIcons);
                                if (syncHp) bar.SetHP(hp, maxHp);
                            }));
                        }
                        break;
                    }
                    case HitResolvedEvent hit:
                    {
                        if (hit.Target == null || hit.User == null) break;
                        string logMsg;
                        if (hit.IsHeal)
                        {
                            logMsg = $"{hit.User.DisplayName} heals {hit.Target.DisplayName} for {hit.Value} HP";
                        }
                        else if (hit.DidHit)
                        {
                            string critStr = hit.IsCritical ? " (CRIT!)" : "";
                            logMsg = $"{hit.User.DisplayName} -> {hit.Target.DisplayName}: {hit.Value} dmg{critStr}";
                        }
                        else
                        {
                            logMsg = $"{hit.User.DisplayName} -> {hit.Target.DisplayName}: MISS!";
                        }

                        var view = _view;
                        steps.Add(new ActionStep($"UI Log {hit.User.DisplayName}", () => view.AddLog(logMsg)));
                        break;
                    }
                    case StatusAppliedEvent statusEvt:
                    {
                        if (statusEvt.Target == null) break;
                        string statusName = statusEvt.StatusType.ToString();
                        if ((statusEvt.StatusType == StatusType.Buff || statusEvt.StatusType == StatusType.Debuff) && statusEvt.TargetStat.HasValue)
                        {
                            statusName = $"{statusEvt.TargetStat.Value} {statusEvt.StatusType}";
                        }

                        string logMsg = statusEvt.Succeeded
                            ? $"{statusEvt.Target.DisplayName} afflicted with {statusName}!"
                            : $"{statusEvt.Target.DisplayName} resisted {statusName}.";

                        var view = _view;
                        steps.Add(new ActionStep($"UI Log Status {statusEvt.Target.DisplayName}", () => view.AddLog(logMsg)));
                        break;
                    }
                    case PeriodicEffectEvent periodicEvt:
                    {
                        if (periodicEvt.Target == null) break;
                        string effectName = periodicEvt.StatusType.ToString();
                        string logMsg = periodicEvt.StatusType == StatusType.Restore
                            ? $"{periodicEvt.Target.DisplayName} restored {periodicEvt.Amount} HP from {effectName}"
                            : $"{periodicEvt.Target.DisplayName} takes {periodicEvt.Amount} {effectName} damage";

                        var view = _view;
                        steps.Add(new ActionStep($"UI Log Periodic {periodicEvt.Target.DisplayName}", () => view.AddLog(logMsg)));
                        break;
                    }
                }
            }

            return steps;
        }

        private IAnimationStep BuildHPUpdateStep(CombatCharacter target, int toHP, int maxHP)
        {
            if (target == null || _view == null) return null;

            var bar = _view.HealthBarFor(target);
            if (bar == null) return null;

            Tween tween = bar.CreateHPTween(toHP, maxHP, DefaultHPTweenDuration);
            if (tween != null)
            {
                return new DOTweenStep($"{target.DisplayName} UI HP Update", tween, DefaultHPTweenDuration);
            }

            return new ActionStep($"{target.DisplayName} UI HP Update", () => bar.SetHP(toHP, maxHP));
        }

        private void PresentScopedDefeats(List<DefeatedEvent> defeats)
        {
            if (defeats == null || defeats.Count == 0) return;

            if (!_deferDeathFinalization)
            {
                FinalizeDefeatsImmediately(defeats);
                return;
            }

            var deathParallel = new ParallelStep("Deaths Parallel");
            for (int i = 0; i < defeats.Count; i++)
            {
                AddCharacterDeathSteps(deathParallel, defeats[i].Target);
            }

            if (deathParallel.HasSteps)
            {
                _animationQueue.Enqueue(deathParallel);
            }

            _animationQueue.Enqueue(new ActionStep("Finalize Deaths", () => FinalizeDefeatsImmediately(defeats)));
        }

        private void PresentUnscopedDefeat(DefeatedEvent defeat)
        {
            if (defeat == null || defeat.Target == null) return;

            if (!_deferDeathFinalization)
            {
                FinalizeDefeatSingle(defeat);
                return;
            }

            if (_pendingUnscopedDeathStep != null && !_pendingUnscopedDeathStep.HasStarted && _pendingUnscopedFinalizers != null)
            {
                AddCharacterDeathSteps(_pendingUnscopedDeathStep, defeat.Target);
                _pendingUnscopedFinalizers.Add(defeat);
                return;
            }

            _pendingUnscopedDeathStep = new ParallelStep("Deaths Parallel");
            _pendingUnscopedFinalizers = new List<DefeatedEvent> { defeat };
            AddCharacterDeathSteps(_pendingUnscopedDeathStep, defeat.Target);

            var finalizers = _pendingUnscopedFinalizers;
            if (_pendingUnscopedDeathStep.HasSteps)
            {
                _animationQueue.Enqueue(_pendingUnscopedDeathStep);
            }
            _animationQueue.Enqueue(new ActionStep("Finalize Deaths", () => FinalizeDefeatsImmediately(finalizers)));
        }

        private void AddCharacterDeathSteps(ParallelStep deathParallel, CombatCharacter character)
        {
            if (character == null) return;

            if (character.animator != null)
            {
                deathParallel.AddStep(new AnimatorStep($"{character.DisplayName} Die", character.animator, "Die", DefaultDeathAnimDuration));
            }

            if (character.characterData != null && character.characterData.deathSFX != null)
            {
                deathParallel.AddStep(new PlaySoundStep(character.characterData.deathSFX));
            }
        }

        private void FinalizeDefeatsImmediately(List<DefeatedEvent> defeats)
        {
            if (defeats == null) return;
            for (int i = 0; i < defeats.Count; i++)
            {
                FinalizeDefeatSingle(defeats[i]);
            }
        }

        private void FinalizeDefeatSingle(DefeatedEvent defeat)
        {
            if (defeat == null || defeat.Target == null) return;

            _finalizeDefeat?.Invoke(defeat.Target, defeat.WasCritical);
            _onDefeatFinalized?.Invoke(defeat.Target);
            _view?.ShowDefeatedVisual(defeat.Target);
            _view?.HealthBarFor(defeat.Target)?.Refresh();
        }

        private void PresentDestroyedCharacters(List<CharacterDestroyedEvent> destroyed)
        {
            if (destroyed == null || destroyed.Count == 0) return;

            if (!_deferDeathFinalization)
            {
                DestroyCharactersImmediately(destroyed);
                return;
            }

            for (int i = 0; i < destroyed.Count; i++)
            {
                var target = destroyed[i]?.Target;
                if (target == null) continue;

                string name = target.DisplayName;
                _animationQueue.Enqueue(new ActionStep($"{name} Cleanup", () => DestroyCharacterVisuals(target)));
            }
        }

        private void DestroyCharactersImmediately(List<CharacterDestroyedEvent> destroyed)
        {
            if (destroyed == null) return;
            for (int i = 0; i < destroyed.Count; i++)
            {
                DestroyCharacterVisuals(destroyed[i]?.Target);
            }
        }

        private void DestroyCharacterVisuals(CombatCharacter character)
        {
            if (character == null) return;

            _view?.RemoveHealthBar(character);

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(character.gameObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(character.gameObject);
            }
        }

        private void HandleSafeguardTriggered(SafeguardType type, AnimationQueueState state)
        {
            _pendingUnscopedDeathStep = null;
            _pendingUnscopedFinalizers = null;
        }
    }
}
