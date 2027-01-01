using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class BoundSummonTests
    {
        private GameObject _battleGo;
        private BattleSystem _battleSystem;
        private readonly List<Object> _trackedObjects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            CombatTestHelper.InitializeTestDatabase();

            _battleGo = new GameObject("BattleSystem");
            _battleSystem = _battleGo.AddComponent<BattleSystem>();
            _trackedObjects.Add(_battleGo);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _trackedObjects.Count - 1; i >= 0; i--)
            {
                var obj = _trackedObjects[i];
                if (obj != null && !UnityEditor.EditorUtility.IsPersistent(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _trackedObjects.Clear();

            CombatTestHelper.CleanupTestDatabase();
        }

        private CombatCharacter CreateCharacter(
            string id,
            Team team,
            int rank,
            int maxHP = 100,
            bool leavesPileOnDeath = true,
            bool withAnimator = false)
        {
            var cc = CombatTestHelper.CreateCombatCharacter(id, team, rank, maxHP: maxHP);
            cc.characterData.leavesPileOnDeath = leavesPileOnDeath;
            _trackedObjects.Add(cc.gameObject);
            _trackedObjects.Add(cc.characterData);
            if (cc.characterData.statPerLevel != null)
            {
                foreach (var s in cc.characterData.statPerLevel)
                    _trackedObjects.Add(s);
            }

            if (withAnimator)
            {
                var animator = cc.gameObject.AddComponent<Animator>();
                typeof(CombatCharacter).GetProperty("animator")?.SetValue(cc, animator);
            }

            return cc;
        }

        private void StartBattle(List<CombatCharacter> players, List<CombatCharacter> enemies)
        {
            _battleSystem.StartBattle(players, enemies);
        }

        private CharacterLifecycleManager GetLifecycleManager()
        {
            return (CharacterLifecycleManager)typeof(BattleSystem)
                .GetField("_lifecycleManager", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(_battleSystem);
        }

        private List<IAnimationStep> GetQueuedSteps()
        {
            var field = typeof(AnimationQueueProcessor).GetField(
                "_queue",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var queue = (Queue<IAnimationStep>)field.GetValue(_battleSystem.animationQueue);
            return new List<IAnimationStep>(queue);
        }

        private List<IAnimationStep> GetParallelChildSteps(ParallelStep parallel)
        {
            var field = typeof(ParallelStep).GetField(
                "_steps",
                BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<IAnimationStep>)field.GetValue(parallel);
        }

        private void StepQueueStartAndFinish()
        {
            var startMethod = typeof(AnimationQueueProcessor).GetMethod(
                "StartNextEntry",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var finishMethod = typeof(AnimationQueueProcessor).GetMethod(
                "FinishCurrentEntry",
                BindingFlags.NonPublic | BindingFlags.Instance);

            startMethod.Invoke(_battleSystem.animationQueue, null);
            finishMethod.Invoke(_battleSystem.animationQueue, null);
        }

        [Test]
        public void BoundSummon_DiesWhenBossDefeated_NoPileAndTriggersVictory()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false);
            var add = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 80, leavesPileOnDeath: true);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            _battleSystem.RegisterSpawnedCharacter(add, boundToSummoner: boss);

            boss.TakeDamage(boss.currentHP);

            Assert.AreEqual(LifeState.Destroyed, boss.state, "Boss should be Destroyed.");
            Assert.AreEqual(LifeState.Destroyed, add.state, "Bound add should be Destroyed (bypassing Pile via crit).");
            Assert.AreEqual(0, _battleSystem.EnemyTeam.Count, "Enemy team should be empty after boss and bound add die.");
            Assert.AreEqual(BattleOutcome.Victory, outcome, "Victory should trigger once boss and bound add are defeated.");
        }

        [Test]
        public void DeferredDeath_BossDiesAndRemovedBeforeAddsDie_NoPrematureVictory()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100, withAnimator: true);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false, withAnimator: true);
            var add1 = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 80, leavesPileOnDeath: true, withAnimator: true);
            var add2 = CreateCharacter("add_2", Team.Enemy, 3, maxHP: 80, leavesPileOnDeath: true, withAnimator: true);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });

            // Enable deferred death finalization (PlayMode choreography)
            var lifecycle = GetLifecycleManager();
            _battleSystem.PresentationDirector.Initialize(
                _battleSystem.animationQueue,
                lifecycle.FinalizeDefeat,
                _battleSystem.EventRecorder.SyncCharacterHP,
                deferDeathFinalization: true);

            _battleSystem.RegisterSpawnedCharacter(add1, boundToSummoner: boss);
            _battleSystem.RegisterSpawnedCharacter(add2, boundToSummoner: boss);

            // 1. Boss takes lethal damage -> boss enters Dying; adds must stay Alive until boss finishes dying
            boss.TakeDamage(boss.currentHP);

            Assert.AreEqual(LifeState.Dying, boss.state, "Boss should be in Dying state during death animation.");
            Assert.AreEqual(LifeState.Alive, add1.state, "Add 1 must remain Alive while boss death animation plays.");
            Assert.AreEqual(LifeState.Alive, add2.state, "Add 2 must remain Alive while boss death animation plays.");
            Assert.IsNull(outcome, "Victory must not trigger while boss is still dying and adds are Alive.");

            var initialSteps = GetQueuedSteps();
            Assert.AreEqual(2, initialSteps.Count, "Expected [Deaths Parallel (boss), Finalize Deaths].");
            Assert.IsInstanceOf<ParallelStep>(initialSteps[0]);
            Assert.AreEqual(1, GetParallelChildSteps((ParallelStep)initialSteps[0]).Count);
            Assert.AreEqual("boss Die", GetParallelChildSteps((ParallelStep)initialSteps[0])[0].Name);

            // 2. Boss Die animation finishes
            StepQueueStartAndFinish();
            Assert.AreEqual(LifeState.Alive, add1.state, "Add 1 still Alive right before FinalizeDefeat.");
            Assert.AreEqual(LifeState.Alive, add2.state, "Add 2 still Alive right before FinalizeDefeat.");

            // 3. Boss Finalize Deaths runs -> boss Destroyed & removed, then adds enter Dying; still NO early Victory!
            StepQueueStartAndFinish();

            Assert.AreEqual(LifeState.Destroyed, boss.state, "Boss should now be Destroyed.");
            Assert.IsFalse(_battleSystem.EnemyTeam.Contains(boss), "Boss should be removed from enemy team.");
            Assert.AreEqual(LifeState.Dying, add1.state, "Add 1 should now enter Dying after boss finalized.");
            Assert.AreEqual(LifeState.Dying, add2.state, "Add 2 should now enter Dying after boss finalized.");
            Assert.IsNull(outcome, "Victory must NOT trigger while adds are still playing their death animations.");

            // Verify queued order: Boss Cleanup -> Adds Deaths Parallel (both together) -> Finalize Deaths
            var followUpSteps = GetQueuedSteps();
            int bossCleanupIdx = followUpSteps.FindIndex(s => s.Name == "boss Cleanup");
            int addsDeathIdx = followUpSteps.FindIndex(s => s is ParallelStep && s.Name == "Deaths Parallel");
            int addsFinalizeIdx = followUpSteps.FindIndex(s => s.Name == "Finalize Deaths");

            Assert.GreaterOrEqual(bossCleanupIdx, 0, "Expected boss Cleanup step.");
            Assert.Greater(addsDeathIdx, bossCleanupIdx, "Boss Cleanup should run before adds' Deaths Parallel.");
            Assert.Greater(addsFinalizeIdx, addsDeathIdx, "Adds' Finalize Deaths should run after adds' Deaths Parallel.");

            var addDeathChildren = GetParallelChildSteps((ParallelStep)followUpSteps[addsDeathIdx]);
            Assert.AreEqual(2, addDeathChildren.Count, "Both bound adds should play their Die animations simultaneously.");
            Assert.AreEqual("add_1 Die", addDeathChildren[0].Name);
            Assert.AreEqual("add_2 Die", addDeathChildren[1].Name);

            // 4. Drain remaining steps (Boss Cleanup -> Adds Deaths Parallel -> Adds Finalize Deaths -> Add Cleanups)
            int safety = 0;
            while (_battleSystem.animationQueue.IsBusy && safety++ < 20)
            {
                StepQueueStartAndFinish();
            }

            Assert.AreEqual(LifeState.Destroyed, add1.state, "Add 1 should be Destroyed (no Pile).");
            Assert.AreEqual(LifeState.Destroyed, add2.state, "Add 2 should be Destroyed (no Pile).");
            Assert.AreEqual(0, _battleSystem.EnemyTeam.Count, "Enemy team should be empty.");
            Assert.AreEqual(BattleOutcome.Victory, outcome, "Victory should trigger once adds finish dying.");
        }

        [Test]
        public void PersistentSummon_SurvivesWhenBossDefeated()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false);
            var persistentAdd = CreateCharacter("fragment", Team.Enemy, 2, maxHP: 60);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            // Persistent summon: boundToSummoner omitted (null)
            _battleSystem.RegisterSpawnedCharacter(persistentAdd);

            boss.TakeDamage(boss.currentHP);

            Assert.AreEqual(LifeState.Destroyed, boss.state);
            Assert.AreEqual(LifeState.Alive, persistentAdd.state, "Persistent summon must survive boss defeat.");
            Assert.AreEqual(60, persistentAdd.currentHP, "Persistent summon HP must be untouched.");
            Assert.IsNull(outcome, "Victory must not trigger while persistent summon is still Alive.");
        }

        [Test]
        public void MultipleBoundSummons_AllDieWhenBossDefeated()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false);
            var add1 = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 50, leavesPileOnDeath: true);
            var add2 = CreateCharacter("add_2", Team.Enemy, 3, maxHP: 70, leavesPileOnDeath: true);
            var add3 = CreateCharacter("add_3", Team.Enemy, 4, maxHP: 90, leavesPileOnDeath: true);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            _battleSystem.RegisterSpawnedCharacter(add1, boss);
            _battleSystem.RegisterSpawnedCharacter(add2, boss);
            _battleSystem.RegisterSpawnedCharacter(add3, boss);

            boss.TakeDamage(boss.currentHP);

            Assert.AreEqual(LifeState.Destroyed, add1.state);
            Assert.AreEqual(LifeState.Destroyed, add2.state);
            Assert.AreEqual(LifeState.Destroyed, add3.state);
            Assert.AreEqual(0, _battleSystem.EnemyTeam.Count);
            Assert.AreEqual(BattleOutcome.Victory, outcome);
        }

        [Test]
        public void BoundAddDefeatedFirst_ThenBossDefeated_NoErrorsAndVictory()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false);
            var add = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 50, leavesPileOnDeath: false);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            _battleSystem.RegisterSpawnedCharacter(add, boss);

            add.TakeDamage(add.currentHP);
            Assert.AreEqual(LifeState.Destroyed, add.state);
            Assert.IsNull(outcome, "Victory should not trigger while boss is still alive.");

            Assert.DoesNotThrow(() => boss.TakeDamage(boss.currentHP));
            Assert.AreEqual(LifeState.Destroyed, boss.state);
            Assert.AreEqual(BattleOutcome.Victory, outcome);
        }

        [Test]
        public void BoundAddAlreadyPile_SkippedWhenBossDefeated()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: false);
            var add = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 60, leavesPileOnDeath: true);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            _battleSystem.RegisterSpawnedCharacter(add, boss);

            // Non-critical kill turns add into a Pile
            add.TakeDamage(add.currentHP, isCritical: false);
            Assert.AreEqual(LifeState.Pile, add.state);
            int pileHPBefore = add.currentHP;

            boss.TakeDamage(boss.currentHP);

            Assert.AreEqual(LifeState.Pile, add.state, "Existing add Pile should be skipped and left to decay.");
            Assert.AreEqual(pileHPBefore, add.currentHP, "Existing add Pile should not take extra damage.");
            Assert.AreEqual(BattleOutcome.Victory, outcome, "Victory should trigger since no enemy is Alive.");
        }

        [Test]
        public void BossBecomesPile_StillKillsBoundAdds()
        {
            var player = CreateCharacter("ceci", Team.Player, 1, maxHP: 100);
            var boss = CreateCharacter("boss", Team.Enemy, 1, maxHP: 200, leavesPileOnDeath: true);
            var add = CreateCharacter("add_1", Team.Enemy, 2, maxHP: 80, leavesPileOnDeath: true);

            BattleOutcome? outcome = null;
            _battleSystem.OnBattleEnded += o => outcome = o;

            StartBattle(new List<CombatCharacter> { player }, new List<CombatCharacter> { boss });
            _battleSystem.RegisterSpawnedCharacter(add, boss);

            // Non-critical kill turns boss into a Pile
            boss.TakeDamage(boss.currentHP, isCritical: false);

            Assert.AreEqual(LifeState.Pile, boss.state, "Boss should become a Pile.");
            Assert.AreEqual(LifeState.Destroyed, add.state, "Bound add must still die even when boss becomes a Pile.");
            Assert.AreEqual(BattleOutcome.Victory, outcome, "Victory should trigger once bound add is destroyed.");
        }
    }
}

