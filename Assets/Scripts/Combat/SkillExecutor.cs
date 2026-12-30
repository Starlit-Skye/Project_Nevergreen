using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Executes combat skills, orchestrates hit/damage/status calculations and Riposte counters,
    /// records immutable SkillExecutionReports via CombatEventRecorder, and hands them off to ICombatPresenter.
    /// </summary>
    public class SkillExecutor
    {
        public event Action<SkillContext> OnBeforeDamageCalculation;
        public event Action<SkillContext, CombatCharacter> OnBeforeDamageCalculationPerTarget;
        public event Action<CombatCharacter, SkillData, SkillContext> OnActionResolved;

        private AnimationQueueProcessor _bannerQueue;
        private EnemySkillBanner _enemySkillBanner;
        private BattleSystem _battleSystem;
        private CombatEventRecorder _recorder;
        private ICombatPresenter _presenter;

        public void Initialize(
            AnimationQueueProcessor animationQueue,
            EnemySkillBanner enemySkillBanner,
            BattleSystem battleSystem,
            CombatEventRecorder recorder = null,
            ICombatPresenter presenter = null)
        {
            _bannerQueue = animationQueue;
            _enemySkillBanner = enemySkillBanner;
            _battleSystem = battleSystem;
            _recorder = recorder;

            if (presenter != null)
            {
                _presenter = presenter;
            }
            else if (animationQueue != null)
            {
                var defaultDirector = new CombatPresentationDirector();
                defaultDirector.Initialize(animationQueue, finalizeDefeat: null);
                _presenter = defaultDirector;
            }
            else
            {
                _presenter = null;
            }
        }

        public void TriggerBeforeDamageCalculationPerTarget(SkillContext ctx, CombatCharacter target)
        {
            OnBeforeDamageCalculationPerTarget?.Invoke(ctx, target);
        }

        public void QueueEnemySkill(CombatCharacter user, SkillData skill, List<CombatCharacter> targets, System.Random rng)
        {
            if (_enemySkillBanner != null && _bannerQueue != null && user.team == Team.Enemy)
            {
                _bannerQueue.Enqueue(new ActionStep($"{user.DisplayName} Start {skill.displayName}", () =>
                {
                    if (user == null || !user.IsAlive || skill == null) return;
                    _bannerQueue.Enqueue(new ActionStep($"{user.DisplayName} Skill Banner Show", () => _enemySkillBanner.Show(skill.displayName)));
                    _bannerQueue.Enqueue(new WaitTimerStep($"{user.DisplayName} Skill Banner Wait", _enemySkillBanner.AppearDuration));
                    _bannerQueue.Enqueue(new ActionStep($"{user.DisplayName} Execute {skill.displayName}", () => Execute(user, skill, targets, rng)));
                }));
            }
            else
            {
                Execute(user, skill, targets, rng);
            }
        }

        public void Execute(CombatCharacter user, SkillData skill, List<CombatCharacter> targets, System.Random rng)
        {
            bool capturingFormation = _battleSystem != null;
            bool formationFlushed = false;

            if (capturingFormation)
            {
                _battleSystem.BeginFormationVisualCapture();
            }

            SkillExecutionReport rootReport = null;
            try
            {
                rootReport = ExecuteSimulation(user, skill, targets, rng, isCounter: false);
            }
            catch
            {
                if (capturingFormation && !formationFlushed)
                {
                    formationFlushed = true;
                    _battleSystem.EndFormationVisualCapture();
                }
                throw;
            }

            Action onUiBatchOpen = capturingFormation
                ? () =>
                {
                    if (!formationFlushed)
                    {
                        formationFlushed = true;
                        _battleSystem.EndFormationVisualCapture();
                    }
                }
                : null;

            if (_presenter != null)
            {
                _presenter.Present(rootReport, onUiBatchOpen);
            }

            if (capturingFormation && !formationFlushed)
            {
                formationFlushed = true;
                _battleSystem.EndFormationVisualCapture();
            }
        }

        private SkillExecutionReport ExecuteSimulation(
            CombatCharacter user,
            SkillData skill,
            List<CombatCharacter> targets,
            System.Random rng,
            bool isCounter)
        {
            // Ensure participants are subscribed even in isolated EditMode tests that bypass StartBattle
            _recorder?.SubscribeCharacter(user);
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    _recorder?.SubscribeCharacter(targets[i]);
                }
            }

            user.RecordSkillUse(skill);

            var ctx = new SkillContext(user, skill, targets, _battleSystem, rng);

            // Allow statuses to modify the skill context
            foreach (var status in user.statusEffects.ToList())
            {
                if (!status.IsExpired)
                {
                    status.OnSkillExecute(ctx);
                }
            }

            Debug.Log($"[SkillExecutor] {user.DisplayName} uses {skill.displayName}" +
                      $" on {string.Join(", ", targets.Select(t => t.DisplayName))}");

            var report = _recorder != null
                ? _recorder.BeginSkillScope(user, skill, isCounter)
                : new SkillExecutionReport(user, new SkillSnapshot(skill, isCounter), isSkillExecution: true, scopeLabel: $"{user.DisplayName}:{skill.displayName}");

            var uniqueAttacked = new HashSet<CombatCharacter>();

            try
            {
                OnBeforeDamageCalculation?.Invoke(ctx);

                for (int hit = 0; hit < ctx.totalHits; hit++)
                {
                    ctx.currentHitIndex = hit;

                    foreach (var target in targets)
                    {
                        if (!target.IsAlive && !target.IsPile && !target.IsDowned) continue;
                        if (target.IsDowned) continue; // Absorbs AOE slot but takes no effects

                        // 1. Resolve Target (single pass — also recorded for Riposte evaluation)
                        CombatCharacter finalTarget = CombatCalculator.GetEffectiveTarget(target, ctx);
                        _recorder?.SubscribeCharacter(finalTarget);
                        ctx.primaryTarget = finalTarget;

                        if (finalTarget != null)
                        {
                            uniqueAttacked.Add(finalTarget);
                        }

                        // Reset accumulated value for this target/hit iteration
                        ctx.calculatedValue = 0;

                        // Roll crit once per target (only for damage skills)
                        if (skill.modifier.IsDamage)
                        {
                            CombatStats userStats = ctx.user.GetEffectiveStats();
                            float critChance = userStats.critChance + skill.modifier.criticalMod;
                            ctx.isCritical = (float)ctx.rng.NextDouble() * 100f < critChance;
                        }

                        // Execute modular skill effects
                        foreach (var effect in skill.effects)
                        {
                            if (effect != null)
                            {
                                effect.Execute(ctx, finalTarget);
                            }
                        }

                        bool isStatusSkill = !skill.modifier.IsDamage && !skill.modifier.IsHeal;
                        if (_recorder != null)
                        {
                            _recorder.RecordHitResolved(
                                user,
                                target,
                                finalTarget,
                                ctx.didHit,
                                ctx.isCritical,
                                ctx.calculatedValue,
                                skill.modifier.IsHeal,
                                isStatusSkill);
                        }
                        else
                        {
                            report.AddEvent(new HitResolvedEvent(
                                user,
                                target,
                                finalTarget,
                                ctx.didHit,
                                ctx.isCritical,
                                ctx.calculatedValue,
                                skill.modifier.IsHeal,
                                isStatusSkill));
                        }

                        // Notify gameplay listeners (traits, statuses, boss controllers)
                        OnActionResolved?.Invoke(user, skill, ctx);
                    }
                }

                // Evaluate Riposte triggers once after all hits complete (respects multi-hit stun/kill)
                if (!isCounter && skill.targetScope == TargetScope.Enemies && user.IsAlive)
                {
                    foreach (var riposter in uniqueAttacked)
                    {
                        if (!riposter.IsAlive || riposter.isStunned) continue;

                        var riposteStatus = riposter.statusEffects.FirstOrDefault(s => s.type == StatusType.Riposte && !s.IsExpired);
                        if (riposteStatus != null)
                        {
                            ExecuteRiposteCounter(riposter, user, riposteStatus.amplitude, rng, report);
                        }
                    }
                }
            }
            finally
            {
                if (_recorder != null)
                {
                    _recorder.EndScope();
                }
            }

            return report;
        }

        private void ExecuteRiposteCounter(
            CombatCharacter riposter,
            CombatCharacter target,
            int amplitude,
            System.Random rng,
            SkillExecutionReport parentReport)
        {
            var riposteSkill = ScriptableObject.CreateInstance<SkillData>();
            riposteSkill.skillId = "riposte_counter";
            riposteSkill.displayName = "Riposte Counter";
            riposteSkill.modifier = new SkillModifier
            {
                damagePercent = amplitude / 100f
            };
            riposteSkill.targetScope = TargetScope.Enemies;
            riposteSkill.effects.Add(new DamageEffect());

            if (riposter.characterData != null)
            {
                riposteSkill.animationClip = riposter.characterData.riposteClip;
                riposteSkill.sfx = riposter.characterData.riposteSFX;
            }

            Debug.Log($"[SkillExecutor] {riposter.DisplayName} counter-attacks {target.DisplayName} with {amplitude}% amplitude!");

            try
            {
                var counterReport = ExecuteSimulation(riposter, riposteSkill, new List<CombatCharacter> { target }, rng, isCounter: true);
                if (_recorder == null)
                {
                    parentReport.AddCounter(counterReport);
                }
            }
            finally
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(riposteSkill);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(riposteSkill);
                }
            }
        }
    }
}
