using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class RiposteTests
    {
        private CombatConfig config;
        private CombatCharacter attacker;
        private CombatCharacter target;
        private CombatCharacter guardian;

        [SetUp]
        public void Setup()
        {
            CombatTestHelper.InitializeTestDatabase();
            config = CombatTestHelper.CreateDefaultConfig();
            
            attacker = CombatTestHelper.CreateCombatCharacter("Attacker", Team.Enemy, 1, attack: 20, defense: 0, accuracy: 100, maxHP: 100);
            target = CombatTestHelper.CreateCombatCharacter("Target", Team.Player, 1, attack: 30, defense: 0, accuracy: 100, maxHP: 100);
            guardian = CombatTestHelper.CreateCombatCharacter("Guardian", Team.Player, 2, attack: 40, defense: 0, accuracy: 100, maxHP: 100);
        }

        [TearDown]
        public void Teardown()
        {
            CombatTestHelper.CleanupTestDatabase();
            if (attacker != null) Object.DestroyImmediate(attacker.gameObject);
            if (target != null) Object.DestroyImmediate(target.gameObject);
            if (guardian != null) Object.DestroyImmediate(guardian.gameObject);
            if (config != null) ScriptableObject.DestroyImmediate(config, true);
        }

        private BattleSystem MakeBattleSystem()
        {
            var bsGo = new GameObject("BS");
            var bs = bsGo.AddComponent<BattleSystem>();
            
            // Call StartBattle to initialize internal RNG and teams
            bs.StartBattle(new List<CombatCharacter> { target, guardian }, new List<CombatCharacter> { attacker });

            // Inject a deterministic RNG seed for test predictability
            var rng = new System.Random(42);
            typeof(BattleSystem).GetField("_rng", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(bs, rng);

            return bs;
        }

        private void CallExecuteSkill(BattleSystem bs, CombatCharacter user, SkillData skill, List<CombatCharacter> targets)
        {
            bs.ExecuteSkill(user, skill, targets);
        }

        [Test]
        public void Riposte_TriggersCounterAttack_OnAttackTargeted()
        {
            var bs = MakeBattleSystem();
            
            // Add Riposte to target (100% amplitude)
            target.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialTargetHP = target.currentHP;
            int initialAttackerHP = attacker.currentHP;

            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.Less(target.currentHP, initialTargetHP, "Target should have taken damage from the attack.");
            Assert.Less(attacker.currentHP, initialAttackerHP, "Attacker should have taken damage from the counter-attack.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_DoesNotTrigger_IfStunned()
        {
            var bs = MakeBattleSystem();
            
            target.AddStatus(new RiposteStatusInstance(100, 3));
            
            // Apply stun
            target.AddStatus(new StatusEffectInstance(StatusType.Stun, 1, 1));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Attacker should not take damage because the riposter is stunned.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_DoesNotTrigger_IfStunnedByAttack()
        {
            var bs = MakeBattleSystem();
            
            target.AddStatus(new RiposteStatusInstance(100, 3));
            
            // Create a skill that deals damage AND applies stun with 100% chance
            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());
            var stunEffect = new StatusEffect
            {
                statusType = StatusType.Stun,
                applicationChance = 300f,
                duration = 1
            };
            skill.effects.Add(stunEffect);

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.IsTrue(target.isStunned, "Target should have been stunned by the attack.");
            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Attacker should not take damage because the target was stunned by the attack.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_SubjectToHitCritDefense()
        {
            var bs = MakeBattleSystem();
            
            // Attacker has high dodge, riposter has low accuracy
            attacker.baseStats.dodge = 95;
            target.baseStats.accuracy = 0;
            
            target.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            // Due to accuracy 0 vs dodge 95, the counter-attack should miss
            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Counter-attack should miss due to dodge and accuracy difference.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_NoCircularTrigger()
        {
            var bs = MakeBattleSystem();
            
            // Both have riposte
            target.AddStatus(new RiposteStatusInstance(100, 3));
            attacker.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.Less(attacker.currentHP, initialAttackerHP, "Attacker should take damage from one counter-attack.");
            
            // If circular triggers existed, they would bounce until one died.
            // Since maxHP is 100, and one counter-attack does around 24-36 damage, 
            // if it were circular, attacker HP would be very low or 0.
            Assert.Greater(attacker.currentHP, 40, "Attacker should not be dead from circular counter-attacks.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_GuardRedirection()
        {
            var bs = MakeBattleSystem();
            
            // target is guarded by guardian (Guard status lives on guardian)
            guardian.AddStatus(new GuardStatusInstance(guardian, target, 3));
            
            // guardian has riposte
            guardian.AddStatus(new RiposteStatusInstance(100, 3));
            // target does not have riposte

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialTargetHP = target.currentHP;
            int initialGuardianHP = guardian.currentHP;
            int initialAttackerHP = attacker.currentHP;

            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.AreEqual(initialTargetHP, target.currentHP, "Target should not take damage (guarded).");
            Assert.Less(guardian.currentHP, initialGuardianHP, "Guardian should take damage (interception).");
            Assert.Less(attacker.currentHP, initialAttackerHP, "Attacker should take damage from guardian's riposte.");
            
            Object.DestroyImmediate(bs.gameObject);
        }
        
        [Test]
        public void Riposte_DoesNotTrigger_IfRiposterDies()
        {
            var bs = MakeBattleSystem();
            
            target.AddStatus(new RiposteStatusInstance(100, 3));

            // Create a skill that deals lethal damage
            var skill = CombatTestHelper.CreateDamageSkill(10.0f); // 10x multiplier
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.IsFalse(target.IsAlive, "Target should have died from the attack.");
            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Attacker should not take damage because the riposter died.");
            
            Object.DestroyImmediate(bs.gameObject);
        }

        private static Animator AttachAnimator(CombatCharacter character)
        {
            var anim = character.gameObject.AddComponent<Animator>();
            typeof(CombatCharacter).GetProperty("animator").SetValue(character, anim);
            return anim;
        }

        private static List<IAnimationStep> GetParallelChildSteps(ParallelStep parallel)
        {
            return (List<IAnimationStep>)typeof(ParallelStep)
                .GetField("_steps", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(parallel);
        }

        private static string GetAnimatorStepStateName(AnimatorStep step)
        {
            return (string)typeof(AnimatorStep)
                .GetField("_stateName", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(step);
        }

        [Test]
        public void Riposte_WithAssignedClipAndSfx_EnqueuesAnimatorStepAndSoundStep()
        {
            var bs = MakeBattleSystem();
            AttachAnimator(attacker);
            AttachAnimator(target);

            var riposteClip = new AnimationClip { name = "Target_Riposte_Slash" };
            var riposteSfx = AudioClip.Create("RiposteClang", 1024, 1, 44100, false);
            target.characterData.riposteClip = riposteClip;
            target.characterData.riposteSFX = riposteSfx;

            target.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Enemy_Attack" };
            skill.effects.Add(new DamageEffect());

            var enqueued = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, count) => enqueued.Add(step);

            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            // Expected order when Riposte has a clip:
            // [0] Attack parallel (with interruptible flinch + beat),
            // [1] Riposte parallel (with triggering UI batch merged in, so no 0.5s UI gap),
            // [2] Riposte UI batch
            Assert.GreaterOrEqual(enqueued.Count, 3, "Riposte steps should be enqueued immediately after the triggering attack.");
            Assert.IsTrue(enqueued[0].Name.StartsWith("Attacker:"), $"Expected attacker step first, got {enqueued[0].Name}");
            Assert.AreEqual("Target:Riposte Counter", enqueued[1].Name, "Riposte animation step should immediately follow triggering attack to interrupt flinch.");

            var attackParallel = enqueued[0] as ParallelStep;
            Assert.IsNotNull(attackParallel);
            var attackChildSteps = GetParallelChildSteps(attackParallel);
            Assert.IsTrue(attackChildSteps.OfType<ActionStep>().Any(s => s.Name.EndsWith("_act_interruptible")),
                "Triggering attack animation should be fire-and-forget so Riposte interrupts after the brief beat.");
            Assert.IsFalse(attackChildSteps.OfType<AnimatorStep>().Any(),
                "No blocking AnimatorStep should delay Riposte from interrupting the flinch.");
            Assert.IsTrue(attackChildSteps.OfType<ActionStep>().Any(s => s.Name == "hit_interruptible_Target"),
                "Riposter's flinch should be started fire-and-forget so Riposte can interrupt it.");
            Assert.IsTrue(attackChildSteps.OfType<WaitTimerStep>().Any(s => s.Name == "hit_beat_Target"),
                "A brief flinch beat should be enqueued before Riposte interrupts.");

            var riposteParallel = enqueued[1] as ParallelStep;
            Assert.IsNotNull(riposteParallel);
            var childSteps = GetParallelChildSteps(riposteParallel);

            var userAnimStep = childSteps.OfType<AnimatorStep>().FirstOrDefault(s => s.Name == "Target:Riposte Counter_act");
            Assert.IsNotNull(userAnimStep, "Riposte AnimatorStep should be enqueued.");
            Assert.AreEqual("Target_Riposte_Slash", GetAnimatorStepStateName(userAnimStep));

            var sfxStep = childSteps.OfType<PlaySoundStep>().FirstOrDefault();
            Assert.IsNotNull(sfxStep, "Riposte PlaySoundStep should be enqueued.");
            Assert.AreEqual("PlaySFX_RiposteClang", sfxStep.Name);

            Assert.IsTrue(childSteps.OfType<ParallelStep>().Any(s => s.Name.EndsWith("_UI_Batch")),
                "Triggering attack UI batch should run in parallel with Riposte instead of delaying it.");

            Object.DestroyImmediate(riposteClip);
            Object.DestroyImmediate(riposteSfx);
            Object.DestroyImmediate(skill.animationClip);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_WithNoClipAssigned_LogsWarningAndSkipsUserAnimatorStep()
        {
            var bs = MakeBattleSystem();
            AttachAnimator(attacker);
            AttachAnimator(target);

            target.characterData.riposteClip = null;
            target.characterData.riposteSFX = null;
            target.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Enemy_Attack" };
            skill.effects.Add(new DamageEffect());

            var enqueued = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, count) => enqueued.Add(step);

            LogAssert.Expect(LogType.Warning, "[CombatPresentationDirector] Target has no riposte AnimationClip assigned. Skipping riposte animation.");

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.Less(attacker.currentHP, initialAttackerHP, "Counter-attack damage should still resolve.");

            var riposteParallel = enqueued.OfType<ParallelStep>().FirstOrDefault(s => s.Name == "Target:Riposte Counter");
            Assert.IsNotNull(riposteParallel);
            var childSteps = GetParallelChildSteps(riposteParallel);

            Assert.IsFalse(childSteps.OfType<AnimatorStep>().Any(s => s.Name == "Target:Riposte Counter_act"),
                "No user AnimatorStep should be enqueued when riposteClip is unassigned.");
            Assert.IsTrue(childSteps.OfType<AnimatorStep>().Any(s => s.Name == "hit_Attacker"),
                "Target flinch AnimatorStep should still play when the counter hits.");

            Object.DestroyImmediate(skill.animationClip);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_WhenCounterMisses_StillEnqueuesRiposteAnimationAndSfx()
        {
            var bs = MakeBattleSystem();
            AttachAnimator(attacker);
            AttachAnimator(target);

            var riposteClip = new AnimationClip { name = "Target_Riposte_Miss" };
            var riposteSfx = AudioClip.Create("RiposteWhoosh", 1024, 1, 44100, false);
            target.characterData.riposteClip = riposteClip;
            target.characterData.riposteSFX = riposteSfx;

            // Force counter-attack to miss
            attacker.baseStats.dodge = 95;
            target.baseStats.accuracy = 0;
            target.AddStatus(new RiposteStatusInstance(100, 3));

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Enemy_Attack" };

            var enqueued = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, count) => enqueued.Add(step);

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Counter-attack should have missed.");

            var riposteParallel = enqueued.OfType<ParallelStep>().FirstOrDefault(s => s.Name == "Target:Riposte Counter");
            Assert.IsNotNull(riposteParallel);
            var childSteps = GetParallelChildSteps(riposteParallel);

            var userAnimStep = childSteps.OfType<AnimatorStep>().FirstOrDefault(s => s.Name == "Target:Riposte Counter_act");
            Assert.IsNotNull(userAnimStep, "Riposte AnimatorStep should still play on miss.");
            Assert.AreEqual("Target_Riposte_Miss", GetAnimatorStepStateName(userAnimStep));
            Assert.IsTrue(childSteps.OfType<PlaySoundStep>().Any(s => s.Name == "PlaySFX_RiposteWhoosh"),
                "Riposte SFX should still play on miss.");
            Assert.IsFalse(childSteps.OfType<AnimatorStep>().Any(s => s.Name == "hit_Attacker"),
                "Attacker should not flinch when counter misses.");

            Object.DestroyImmediate(riposteClip);
            Object.DestroyImmediate(riposteSfx);
            Object.DestroyImmediate(skill.animationClip);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_MultipleRiposters_EnqueuesSequentialUniqueClips()
        {
            var bs = MakeBattleSystem();
            AttachAnimator(attacker);
            AttachAnimator(target);
            AttachAnimator(guardian);

            var targetClip = new AnimationClip { name = "Target_Riposte" };
            var guardianClip = new AnimationClip { name = "Guardian_Riposte" };
            target.characterData.riposteClip = targetClip;
            guardian.characterData.riposteClip = guardianClip;

            target.AddStatus(new RiposteStatusInstance(100, 3));
            guardian.AddStatus(new RiposteStatusInstance(100, 3));

            var aoeSkill = CombatTestHelper.CreateDamageSkill(0.5f);
            aoeSkill.guaranteedHit = true;
            aoeSkill.maxTargets = 2;
            aoeSkill.animationClip = new AnimationClip { name = "Enemy_AoE" };
            aoeSkill.effects.Add(new DamageEffect());

            var enqueued = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, count) => enqueued.Add(step);

            CallExecuteSkill(bs, attacker, aoeSkill, new List<CombatCharacter> { target, guardian });

            var riposteSteps = enqueued.OfType<ParallelStep>()
                .Where(s => s.Name.EndsWith(":Riposte Counter"))
                .ToList();

            Assert.AreEqual(2, riposteSteps.Count, "Both riposters should enqueue sequential counter steps.");
            Assert.AreEqual("Target:Riposte Counter", riposteSteps[0].Name);
            Assert.AreEqual("Guardian:Riposte Counter", riposteSteps[1].Name);

            var firstAnim = GetParallelChildSteps(riposteSteps[0]).OfType<AnimatorStep>().First(s => s.Name.EndsWith("_act"));
            var secondAnim = GetParallelChildSteps(riposteSteps[1]).OfType<AnimatorStep>().First(s => s.Name.EndsWith("_act"));

            Assert.AreEqual("Target_Riposte", GetAnimatorStepStateName(firstAnim));
            Assert.AreEqual("Guardian_Riposte", GetAnimatorStepStateName(secondAnim));

            Object.DestroyImmediate(targetClip);
            Object.DestroyImmediate(guardianClip);
            Object.DestroyImmediate(aoeSkill.animationClip);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_Reapply_DoesNotAddSecondInstance()
        {
            int statsChangedCount = 0;
            target.OnStatsChanged += _ => statsChangedCount++;

            var first = new RiposteStatusInstance(50, 3) { Source = target };
            var second = new RiposteStatusInstance(120, 2) { Source = guardian };

            Assert.IsTrue(target.AddStatus(first));
            Assert.IsTrue(target.AddStatus(second));

            var ripostes = target.statusEffects.Where(s => s.type == StatusType.Riposte && !s.IsExpired).ToList();
            Assert.AreEqual(1, ripostes.Count, "Re-applying Riposte must not add a second instance.");
            Assert.AreSame(second, ripostes[0], "Newest Riposte instance should replace the previous one.");
            Assert.AreEqual(2, ripostes[0].remainingDuration, "Duration should be reset to the new application's duration.");
            Assert.AreEqual(120, ripostes[0].amplitude, "Amplitude should be updated to the new application's value.");
            Assert.AreSame(guardian, ripostes[0].Source, "Source should be updated to the new application's source.");
            Assert.GreaterOrEqual(statsChangedCount, 2, "OnStatsChanged should fire on replacement so UI/tooltips update.");
        }

        [Test]
        public void Riposte_Reapply_ResetsDurationNotAdds()
        {
            target.AddStatus(new RiposteStatusInstance(100, 2));

            // Tick 1 turn: remaining becomes 1
            StatusProcessor.TickDurations(target, config.stunRecoveryResistBonus);
            Assert.AreEqual(1, target.statusEffects.First(s => s.type == StatusType.Riposte).remainingDuration);

            // Re-apply with duration 2 -> resets to 2 (not 1 + 2 = 3, and not 2 + 2 = 4)
            target.AddStatus(new RiposteStatusInstance(100, 2));
            Assert.AreEqual(1, target.statusEffects.Count(s => s.type == StatusType.Riposte));
            Assert.AreEqual(2, target.statusEffects.First(s => s.type == StatusType.Riposte).remainingDuration, "Duration must reset to 2, not stack or add.");

            // Re-apply with shorter duration 1 -> overwrites longer remaining duration 2
            target.AddStatus(new RiposteStatusInstance(100, 1));
            Assert.AreEqual(1, target.statusEffects.Count(s => s.type == StatusType.Riposte));
            Assert.AreEqual(1, target.statusEffects.First(s => s.type == StatusType.Riposte).remainingDuration, "A shorter new duration must still reset/overwrite remaining duration.");
        }

        [Test]
        public void Riposte_Reapply_CounterAttackFiresOnce()
        {
            var bs = MakeBattleSystem();
            AttachAnimator(attacker);
            AttachAnimator(target);

            var riposteClip = new AnimationClip { name = "Target_Riposte_Once" };
            target.characterData.riposteClip = riposteClip;

            // Make damage deterministic-bounded and ensure high HP
            attacker.baseStats.maxHP = 500;
            attacker.currentHP = 500;

            target.AddStatus(new RiposteStatusInstance(50, 2));
            target.AddStatus(new RiposteStatusInstance(100, 3));

            var enqueued = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, count) => enqueued.Add(step);

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Enemy_Attack" };
            skill.effects.Add(new DamageEffect());

            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });

            int counterCount = enqueued.OfType<ParallelStep>().Count(s => s.Name == "Target:Riposte Counter");
            Assert.AreEqual(1, counterCount, "Target with refreshed Riposte must counter-attack only once.");
            // target attack = 30, refreshed amplitude = 100% -> damage range [24..36] (or crit [36..54]); 50% would be [12..18]
            int damageTaken = 500 - attacker.currentHP;
            Assert.GreaterOrEqual(damageTaken, 24, "Counter-attack should use the refreshed amplitude (100%).");

            Object.DestroyImmediate(riposteClip);
            Object.DestroyImmediate(skill.animationClip);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_Expiry_AfterRefresh()
        {
            var bs = MakeBattleSystem();

            target.AddStatus(new RiposteStatusInstance(100, 2));
            StatusProcessor.TickDurations(target, config.stunRecoveryResistBonus); // remaining = 1

            // Refresh to duration 2
            target.AddStatus(new RiposteStatusInstance(100, 2));

            StatusProcessor.TickDurations(target, config.stunRecoveryResistBonus); // remaining = 1
            Assert.IsTrue(target.HasActiveStatus(StatusType.Riposte), "Riposte should still be active with 1 turn remaining.");

            StatusProcessor.TickDurations(target, config.stunRecoveryResistBonus); // remaining = 0 -> removed
            Assert.IsFalse(target.HasActiveStatus(StatusType.Riposte), "Riposte should expire after the refreshed duration elapses.");

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.effects.Add(new DamageEffect());

            int initialAttackerHP = attacker.currentHP;
            CallExecuteSkill(bs, attacker, skill, new List<CombatCharacter> { target });
            Assert.AreEqual(initialAttackerHP, attacker.currentHP, "Expired Riposte must not trigger a counter-attack.");

            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_ReapplyViaStatusEffectAndSelfStatusEffect_RefreshesExistingInstance()
        {
            var bs = MakeBattleSystem();

            // Skill 1: Ally-targeted StatusEffect granting Riposte (amp 60, dur 3)
            var grantSkill = ScriptableObject.CreateInstance<SkillData>();
            grantSkill.skillId = "grant_riposte";
            grantSkill.displayName = "Grant Riposte";
            grantSkill.targetScope = TargetScope.Allies;
            grantSkill.guaranteedHit = true;
            grantSkill.effects.Add(new StatusEffect
            {
                statusType = StatusType.Riposte,
                applicationChance = 100f,
                amplitude = 60,
                duration = 3
            });

            // Skill 2: SelfStatusEffect granting Riposte (amp 90, dur 2)
            var selfSkill = ScriptableObject.CreateInstance<SkillData>();
            selfSkill.skillId = "self_riposte";
            selfSkill.displayName = "Self Riposte";
            selfSkill.targetScope = TargetScope.Self;
            selfSkill.guaranteedHit = true;
            selfSkill.effects.Add(new SelfStatusEffect
            {
                statusType = StatusType.Riposte,
                applicationChance = 100f,
                amplitude = 90,
                duration = 2
            });

            CallExecuteSkill(bs, guardian, grantSkill, new List<CombatCharacter> { target });
            Assert.AreEqual(1, target.statusEffects.Count(s => s.type == StatusType.Riposte));
            Assert.AreEqual(3, target.statusEffects.First(s => s.type == StatusType.Riposte).remainingDuration);
            Assert.AreEqual(60, target.statusEffects.First(s => s.type == StatusType.Riposte).amplitude);

            CallExecuteSkill(bs, target, selfSkill, new List<CombatCharacter> { target });
            var ripostes = target.statusEffects.Where(s => s.type == StatusType.Riposte).ToList();
            Assert.AreEqual(1, ripostes.Count, "Re-applying via SelfStatusEffect must not stack.");
            Assert.IsInstanceOf<RiposteStatusInstance>(ripostes[0]);
            Assert.AreEqual(2, ripostes[0].remainingDuration, "Duration should reset to SelfStatusEffect duration (2).");
            Assert.AreEqual(90, ripostes[0].amplitude, "Amplitude should update to SelfStatusEffect amplitude (90).");

            ScriptableObject.DestroyImmediate(grantSkill);
            ScriptableObject.DestroyImmediate(selfSkill);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Riposte_StatusEffectOnSpawn_AppliedTwice_DoesNotStack()
        {
            var onSpawn = target.gameObject.AddComponent<StatusEffectOnSpawn>();
            onSpawn.statusType = StatusType.Riposte;
            onSpawn.amplitude = 80f;
            onSpawn.duration = 3;

            onSpawn.ApplyTo(target);
            onSpawn.amplitude = 110f;
            onSpawn.duration = 2;
            onSpawn.ApplyTo(target);

            var ripostes = target.statusEffects.Where(s => s.type == StatusType.Riposte).ToList();
            Assert.AreEqual(1, ripostes.Count, "StatusEffectOnSpawn must produce RiposteStatusInstance so Riposte never stacks.");
            Assert.IsInstanceOf<RiposteStatusInstance>(ripostes[0]);
            Assert.AreEqual(2, ripostes[0].remainingDuration);
            Assert.AreEqual(110, ripostes[0].amplitude);
        }
    }
}
