using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class CombatPresentationDirectorTests
    {
        private class FakeHealthBarView : ICombatHealthBarView
        {
            public int LastSetHP = -1;
            public int LastSetMaxHP = -1;
            public int SetHPCallCount;
            public int SetIconsCallCount;
            public int RefreshCallCount;
            public IReadOnlyList<StatusIconSnapshot> LastIcons;

            public Tween CreateHPTween(int toHP, int maxHP, float duration) => null; // Forces ActionStep -> SetHP

            public void SetHP(int hp, int maxHP)
            {
                LastSetHP = hp;
                LastSetMaxHP = maxHP;
                SetHPCallCount++;
            }

            public void SetStatusIcons(IReadOnlyList<StatusIconSnapshot> icons, bool showIcons)
            {
                LastIcons = icons;
                SetIconsCallCount++;
            }

            public void Refresh()
            {
                RefreshCallCount++;
            }
        }

        private class FakePresentationView : ICombatPresentationView
        {
            public readonly Dictionary<CombatCharacter, FakeHealthBarView> Bars = new Dictionary<CombatCharacter, FakeHealthBarView>();
            public readonly List<string> Logs = new List<string>();
            public readonly List<CombatCharacter> DefeatedVisuals = new List<CombatCharacter>();
            public readonly List<CombatCharacter> RemovedHealthBars = new List<CombatCharacter>();

            public FakeHealthBarView Register(CombatCharacter c)
            {
                var bar = new FakeHealthBarView();
                Bars[c] = bar;
                return bar;
            }

            public ICombatHealthBarView HealthBarFor(CombatCharacter character)
            {
                return character != null && Bars.TryGetValue(character, out var bar) ? bar : null;
            }

            public void AddLog(string line) => Logs.Add(line);
            public void ShowDefeatedVisual(CombatCharacter character) => DefeatedVisuals.Add(character);
            public void RemoveHealthBar(CombatCharacter character)
            {
                if (character != null)
                {
                    Bars.Remove(character);
                    RemovedHealthBars.Add(character);
                }
            }
        }

        private readonly List<Object> _created = new List<Object>();
        private CombatConfig _config;

        [SetUp]
        public void SetUp()
        {
            CombatTestHelper.InitializeTestDatabase();
            _config = CombatTestHelper.CreateDefaultConfig();
        }

        [TearDown]
        public void TearDown()
        {
            CombatTestHelper.CleanupTestDatabase();
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                var obj = _created[i];
                if (obj != null && !UnityEditor.EditorUtility.IsPersistent(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _created.Clear();
            if (_config != null) ScriptableObject.DestroyImmediate(_config, true);
        }

        private CombatCharacter CreateCharacter(string name, Team team, int rank, int maxHP = 100, int attack = 20)
        {
            var c = CombatTestHelper.CreateCombatCharacter(name, team, rank, attack: attack, defense: 0, accuracy: 100, maxHP: maxHP);
            var anim = c.gameObject.AddComponent<Animator>();
            typeof(CombatCharacter).GetProperty("animator").SetValue(c, anim);
            _created.Add(c.gameObject);
            return c;
        }

        private static List<IAnimationStep> GetQueuedSteps(AnimationQueueProcessor queue)
        {
            var field = typeof(AnimationQueueProcessor).GetField("_queue", BindingFlags.NonPublic | BindingFlags.Instance);
            return new List<IAnimationStep>((Queue<IAnimationStep>)field.GetValue(queue));
        }

        private static List<IAnimationStep> GetParallelChildSteps(ParallelStep parallel)
        {
            var field = typeof(ParallelStep).GetField("_steps", BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<IAnimationStep>)field.GetValue(parallel);
        }

        [Test]
        public void Recorder_CapturesHpBeforeAfter_AndCoalescesConsecutiveStatsEvents()
        {
            var recorder = new CombatEventRecorder();
            var target = CreateCharacter("Target", Team.Player, 1, maxHP: 50);
            recorder.SubscribeCharacter(target);

            recorder.BeginScope("TestScope");
            target.TakeDamage(15);
            target.AddStatus(new StatusEffectInstance(StatusType.Bleed, 5, 2));
            target.AddStatus(new StatusEffectInstance(StatusType.Blight, 5, 2));
            target.Heal(10);
            var report = recorder.EndScope();

            var dmg = report.Events.OfType<DamageEvent>().Single();
            Assert.AreEqual(50, dmg.HpBefore);
            Assert.AreEqual(35, dmg.HpAfter);
            Assert.AreEqual(15, dmg.Amount);

            var statsEvents = report.Events.OfType<StatsChangedEvent>().ToList();
            Assert.AreEqual(1, statsEvents.Count, "Consecutive StatsChangedEvent for the same target should coalesce.");
            Assert.AreEqual(2, statsEvents[0].Icons.Count);

            var heal = report.Events.OfType<HealEvent>().Single();
            Assert.AreEqual(35, heal.HpBefore);
            Assert.AreEqual(45, heal.HpAfter);

            recorder.UnsubscribeAll();
        }

        [Test]
        public void Director_DamagePlusStatus_DoesNotUpdateHPBarBeforeQueueStepRuns()
        {
            var bsGo = new GameObject("BS");
            _created.Add(bsGo);
            var bs = bsGo.AddComponent<BattleSystem>();

            var attacker = CreateCharacter("Attacker", Team.Enemy, 1, maxHP: 100, attack: 20);
            var target = CreateCharacter("Target", Team.Player, 1, maxHP: 100, attack: 20);
            bs.StartBattle(new List<CombatCharacter> { target }, new List<CombatCharacter> { attacker });

            var view = new FakePresentationView();
            var targetBar = view.Register(target);
            bs.PresentationDirector.SetView(view);

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Venom_Strike" };
            _created.Add(skill.animationClip);
            skill.effects.Add(new DamageEffect());
            skill.effects.Add(new StatusEffect { statusType = StatusType.Blight, applicationChance = 300f, amplitude = 20, duration = 2 });

            bs.ExecuteSkill(attacker, skill, new List<CombatCharacter> { target });

            // Nothing should have mutated the passive view synchronously during simulation
            Assert.AreEqual(0, targetBar.SetHPCallCount, "HP bar must not update synchronously before the queued UI step plays.");
            Assert.AreEqual(0, targetBar.SetIconsCallCount, "Status icons must not update synchronously before the queued UI step plays.");
            Assert.AreEqual(0, view.Logs.Count, "Combat log must not update synchronously before the queued UI step plays.");

            // Running the queued UI batch step applies HP, icons, and logs in order
            var steps = GetQueuedSteps(bs.animationQueue);
            Assert.AreEqual(2, steps.Count, "Expected [Attack Parallel, UI Batch].");
            steps[1].Start();

            Assert.AreEqual(1, targetBar.SetHPCallCount, "HP should update exactly once (not snapped twice by StatsChangedEvent).");
            Assert.AreEqual(target.currentHP, targetBar.LastSetHP);
            Assert.AreEqual(1, targetBar.SetIconsCallCount);
            Assert.GreaterOrEqual(view.Logs.Count, 2, "Hit log and status log should both play in UI batch.");
        }

        [Test]
        public void Director_AoeKillsOneAllyAndTriggersAnimatedRiposteFromAnother_EnqueuesDeathsAfterRiposte()
        {
            var bsGo = new GameObject("BS");
            _created.Add(bsGo);
            var bs = bsGo.AddComponent<BattleSystem>();

            var enemy = CreateCharacter("Enemy", Team.Enemy, 1, maxHP: 100, attack: 40);
            var fragileAlly = CreateCharacter("FragileAlly", Team.Player, 1, maxHP: 10, attack: 10);
            var riposter = CreateCharacter("Riposter", Team.Player, 2, maxHP: 100, attack: 25);

            var riposteClip = new AnimationClip { name = "Riposter_Counter" };
            _created.Add(riposteClip);
            riposter.characterData.riposteClip = riposteClip;

            bs.StartBattle(new List<CombatCharacter> { fragileAlly, riposter }, new List<CombatCharacter> { enemy });

            // Enable deferred death finalization (PlayMode behavior) to verify death steps are never stranded
            bs.PresentationDirector.Initialize(
                bs.animationQueue,
                ((CharacterLifecycleManager)typeof(BattleSystem).GetField("_lifecycleManager", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bs)).FinalizeDefeat,
                bs.EventRecorder.SyncCharacterHP,
                deferDeathFinalization: true);

            riposter.AddStatus(new StatusEffectInstance(StatusType.Riposte, 100, 3));

            var aoeSkill = CombatTestHelper.CreateDamageSkill(1.0f);
            aoeSkill.guaranteedHit = true;
            aoeSkill.maxTargets = 2;
            aoeSkill.animationClip = new AnimationClip { name = "Enemy_Cleave" };
            _created.Add(aoeSkill.animationClip);
            aoeSkill.effects.Add(new DamageEffect());

            bs.ExecuteSkill(enemy, aoeSkill, new List<CombatCharacter> { fragileAlly, riposter });

            var steps = GetQueuedSteps(bs.animationQueue);
            Assert.IsTrue(steps.Any(s => s.Name == "Riposter:Riposte Counter"), "Riposte animation should be queued.");
            Assert.IsTrue(steps.Any(s => s.Name == "Deaths Parallel"), "AoE victim death must not be stranded when Riposte triggers.");
            Assert.IsTrue(steps.Any(s => s.Name == "Finalize Deaths"), "Finalize Deaths must be queued.");

            int riposteIdx = steps.FindIndex(s => s.Name == "Riposter:Riposte Counter");
            int deathsIdx = steps.FindIndex(s => s.Name == "Deaths Parallel");
            Assert.Greater(deathsIdx, riposteIdx, "Deaths Parallel should play after Riposte finishes.");
        }

        [Test]
        public void Director_MultiHitStunsRiposterOnSecondHit_UsesNormalFlinchAndSkipsRiposte()
        {
            var bsGo = new GameObject("BS");
            _created.Add(bsGo);
            var bs = bsGo.AddComponent<BattleSystem>();

            var attacker = CreateCharacter("Attacker", Team.Enemy, 1, maxHP: 100, attack: 10);
            var target = CreateCharacter("Target", Team.Player, 1, maxHP: 100, attack: 20);
            var riposteClip = new AnimationClip { name = "Target_Riposte" };
            _created.Add(riposteClip);
            target.characterData.riposteClip = riposteClip;

            bs.StartBattle(new List<CombatCharacter> { target }, new List<CombatCharacter> { attacker });
            target.AddStatus(new StatusEffectInstance(StatusType.Riposte, 100, 3));

            var multiHitStun = CombatTestHelper.CreateDamageSkill(0.5f);
            multiHitStun.guaranteedHit = true;
            multiHitStun.hitCount = 2;
            multiHitStun.animationClip = new AnimationClip { name = "Double_Bash" };
            _created.Add(multiHitStun.animationClip);
            multiHitStun.effects.Add(new DamageEffect());
            multiHitStun.effects.Add(new StatusEffect { statusType = StatusType.Stun, applicationChance = 300f, duration = 1 });

            bs.ExecuteSkill(attacker, multiHitStun, new List<CombatCharacter> { target });

            var steps = GetQueuedSteps(bs.animationQueue);
            Assert.IsFalse(steps.Any(s => s.Name == "Target:Riposte Counter"), "Stunned riposter must not counter-attack.");

            var attackParallel = steps[0] as ParallelStep;
            Assert.IsNotNull(attackParallel);
            var children = GetParallelChildSteps(attackParallel);
            Assert.IsTrue(children.OfType<AnimatorStep>().Any(s => s.Name == "hit_Target"),
                "When multi-hit stuns the riposter, normal blocking flinch should be used instead of interruptible flinch.");
            Assert.IsFalse(children.OfType<ActionStep>().Any(s => s.Name == "hit_interruptible_Target"));
        }

        [Test]
        public void Director_PileDestroyedByAttack_EnqueuesCleanupAfterAttackAndRemovesHealthBar()
        {
            var bsGo = new GameObject("BS");
            _created.Add(bsGo);
            var bs = bsGo.AddComponent<BattleSystem>();

            var attacker = CreateCharacter("Attacker", Team.Player, 1, maxHP: 100, attack: 30);
            var pile = CreateCharacter("FallenEnemy", Team.Enemy, 1, maxHP: 20, attack: 10);
            var backEnemy = CreateCharacter("BackEnemy", Team.Enemy, 2, maxHP: 50, attack: 10);

            bs.StartBattle(new List<CombatCharacter> { attacker }, new List<CombatCharacter> { pile, backEnemy });

            var lifecycle = (CharacterLifecycleManager)typeof(BattleSystem)
                .GetField("_lifecycleManager", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(bs);
            bs.PresentationDirector.Initialize(
                bs.animationQueue,
                lifecycle.FinalizeDefeat,
                bs.EventRecorder.SyncCharacterHP,
                deferDeathFinalization: true);

            var view = new FakePresentationView();
            view.Register(pile);
            bs.PresentationDirector.SetView(view);

            pile.state = LifeState.Pile;
            pile.currentHP = 10;
            bs.EventRecorder.SyncCharacterHP(pile);

            var skill = CombatTestHelper.CreateDamageSkill(1.0f);
            skill.guaranteedHit = true;
            skill.animationClip = new AnimationClip { name = "Strike_Clip" };
            _created.Add(skill.animationClip);
            skill.effects.Add(new DamageEffect());

            bs.ExecuteSkill(attacker, skill, new List<CombatCharacter> { pile });

            Assert.AreEqual(LifeState.Destroyed, pile.state);
            Assert.IsFalse(bs.EnemyTeam.Contains(pile), "Destroyed pile should be removed from team.");
            Assert.AreEqual(1, backEnemy.rank, "Formation should be compacted.");

            var steps = GetQueuedSteps(bs.animationQueue);
            int attackIdx = steps.FindIndex(s => s.Name.StartsWith("Attacker:"));
            int cleanupIdx = steps.FindIndex(s => s.Name == "FallenEnemy Cleanup");
            Assert.GreaterOrEqual(attackIdx, 0, "Attack animation should be queued.");
            Assert.Greater(cleanupIdx, attackIdx, "Pile cleanup must run AFTER the killing blow animation, not before.");
            Assert.AreEqual(0, view.RemovedHealthBars.Count, "HPBar must not be removed before Cleanup step runs.");

            steps[cleanupIdx].Start();
            Assert.AreEqual(1, view.RemovedHealthBars.Count, "Cleanup step should remove the Pile's HPBar.");
            Assert.IsTrue(pile == null, "Cleanup step should destroy the Pile GameObject.");
        }

        [Test]
        public void Director_PileExpiresNaturally_EnqueuesCleanupAndRemovesHealthBar()
        {
            var bsGo = new GameObject("BS");
            _created.Add(bsGo);
            var bs = bsGo.AddComponent<BattleSystem>();

            var hero = CreateCharacter("Hero", Team.Player, 1, maxHP: 100, attack: 20);
            var pile = CreateCharacter("ExpiredPile", Team.Enemy, 1, maxHP: 20, attack: 10);
            var backEnemy = CreateCharacter("BackEnemy", Team.Enemy, 2, maxHP: 50, attack: 10);

            bs.StartBattle(new List<CombatCharacter> { hero }, new List<CombatCharacter> { pile, backEnemy });

            var lifecycle = (CharacterLifecycleManager)typeof(BattleSystem)
                .GetField("_lifecycleManager", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(bs);
            bs.PresentationDirector.Initialize(
                bs.animationQueue,
                lifecycle.FinalizeDefeat,
                bs.EventRecorder.SyncCharacterHP,
                deferDeathFinalization: true);

            var view = new FakePresentationView();
            view.Register(pile);
            bs.PresentationDirector.SetView(view);

            pile.state = LifeState.Pile;
            pile.currentHP = 10;

            // Simulate BattleSystem.EndRound natural Pile expiry
            pile.state = LifeState.Destroyed;

            var steps = GetQueuedSteps(bs.animationQueue);
            var cleanupStep = steps.FirstOrDefault(s => s.Name == "ExpiredPile Cleanup");
            Assert.IsNotNull(cleanupStep, "Naturally expired Pile should enqueue a Cleanup step.");

            cleanupStep.Start();
            Assert.AreEqual(1, view.RemovedHealthBars.Count, "Cleanup step should remove the expired Pile's HPBar.");
            Assert.IsTrue(pile == null, "Cleanup step should destroy the expired Pile GameObject.");
        }

        [Test]
        public void HPBar_Refresh_WhenTargetDestroyed_DeactivatesBar()
        {
            var barGo = new GameObject("HPBar");
            _created.Add(barGo);
            var bar = barGo.AddComponent<Nevergreen.Prototype.HPBar>();

            var target = CreateCharacter("TempTarget", Team.Enemy, 1, maxHP: 20);
            bar.Initialize(target);
            Assert.IsTrue(barGo.activeSelf);

            Object.DestroyImmediate(target.gameObject);
            bar.Refresh();

            Assert.IsFalse(barGo.activeSelf, "HPBar should hide itself when its target GameObject has been destroyed.");
        }
    }
}

