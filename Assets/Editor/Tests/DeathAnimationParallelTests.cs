using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Data;
using Nevergreen.Combat;

namespace Nevergreen.Tests
{
    public class DeathAnimationParallelTests
    {
        private GameObject _queueObj;
        private AnimationQueueProcessor _queue;
        private CharacterLifecycleManager _lifecycle;
        private CombatEventRecorder _recorder;
        private CombatPresentationDirector _director;
        private readonly List<Object> _createdObjects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _queueObj = new GameObject("AnimQueueTest");
            _createdObjects.Add(_queueObj);
            _queue = _queueObj.AddComponent<AnimationQueueProcessor>();

            _lifecycle = new CharacterLifecycleManager();
            _lifecycle.Initialize(null, _queue, null);

            _recorder = new CombatEventRecorder();
            _director = new CombatPresentationDirector();
            _director.Initialize(_queue, _lifecycle.FinalizeDefeat, _recorder.SyncCharacterHP, deferDeathFinalization: true);
            _recorder.OnUnscopedReport += report => _director.Present(report);
        }

        [TearDown]
        public void TearDown()
        {
            _recorder.UnsubscribeAll();
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                var obj = _createdObjects[i];
                if (obj != null && !UnityEditor.EditorUtility.IsPersistent(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _createdObjects.Clear();
        }

        private CombatCharacter CreateTestCharacter(string id, string displayName)
        {
            var go = new GameObject(displayName);
            _createdObjects.Add(go);

            var character = go.AddComponent<CombatCharacter>();
            var data = ScriptableObject.CreateInstance<CharacterData>();
            _createdObjects.Add(data);

            data.characterId = id;
            data.displayName = displayName;
            data.leavesPileOnDeath = true;
            character.characterData = data;
            character.team = Team.Enemy;
            character.baseStats = new CombatStats { maxHP = 20, attack = 5, speed = 5 };
            character.currentHP = 10;

            var animator = go.AddComponent<Animator>();
            typeof(CombatCharacter).GetProperty("animator")?.SetValue(character, animator);

            _recorder.SubscribeCharacter(character);
            return character;
        }

        private List<IAnimationStep> GetQueuedSteps()
        {
            var field = typeof(AnimationQueueProcessor).GetField(
                "_queue",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var queue = (Queue<IAnimationStep>)field.GetValue(_queue);
            return new List<IAnimationStep>(queue);
        }

        private List<IAnimationStep> GetParallelChildSteps(ParallelStep parallel)
        {
            var field = typeof(ParallelStep).GetField(
                "_steps",
                BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<IAnimationStep>)field.GetValue(parallel);
        }

        [Test]
        public void DeathsDuringScope_FlushedAfterBatchAsSingleParallelStepThenFinalize()
        {
            var enemyA = CreateTestCharacter("enemy_a", "Enemy A");
            var enemyB = CreateTestCharacter("enemy_b", "Enemy B");

            _recorder.BeginScope("Skill_UI_Batch");
            enemyA.TakeDamage(20);
            enemyB.TakeDamage(20);
            var report = _recorder.EndScope();

            _director.Present(report, () =>
            {
                _queue.Enqueue(new WaitTimerStep("HPBar_A", 0.3f));
                _queue.Enqueue(new WaitTimerStep("HPBar_B", 0.3f));
            });

            var steps = GetQueuedSteps();
            Assert.AreEqual(3, steps.Count, "Expected [UI_Batch, Deaths Parallel, Finalize Deaths].");

            Assert.IsInstanceOf<ParallelStep>(steps[0]);
            Assert.AreEqual("Skill_UI_Batch", steps[0].Name);
            var batchChildren = GetParallelChildSteps((ParallelStep)steps[0]);
            Assert.AreEqual(2, batchChildren.Count, "UI batch should only contain HP bar steps, not deaths or finalizers.");

            Assert.IsInstanceOf<ParallelStep>(steps[1]);
            Assert.AreEqual("Deaths Parallel", steps[1].Name);
            var deathChildren = GetParallelChildSteps((ParallelStep)steps[1]);
            Assert.AreEqual(2, deathChildren.Count, "Both death animations should be in the same ParallelStep.");
            Assert.AreEqual("Enemy A Die", deathChildren[0].Name);
            Assert.AreEqual("Enemy B Die", deathChildren[1].Name);

            Assert.IsInstanceOf<ActionStep>(steps[2]);
            Assert.AreEqual("Finalize Deaths", steps[2].Name);
        }

        [Test]
        public void DeathsOutsideScope_InSameFrame_MergeIntoSingleParallelStep()
        {
            var enemyA = CreateTestCharacter("enemy_a", "Enemy A");
            var enemyB = CreateTestCharacter("enemy_b", "Enemy B");

            enemyA.TakeDamage(20);
            enemyB.TakeDamage(20);

            var steps = GetQueuedSteps();
            Assert.AreEqual(2, steps.Count, "Expected [Deaths Parallel, Finalize Deaths].");

            Assert.IsInstanceOf<ParallelStep>(steps[0]);
            var deathChildren = GetParallelChildSteps((ParallelStep)steps[0]);
            Assert.AreEqual(2, deathChildren.Count);
            Assert.AreEqual("Enemy A Die", deathChildren[0].Name);
            Assert.AreEqual("Enemy B Die", deathChildren[1].Name);

            Assert.IsInstanceOf<ActionStep>(steps[1]);
            Assert.AreEqual("Finalize Deaths", steps[1].Name);
        }

        [Test]
        public void DeathAfterPreviousParallelStepStarted_CreatesNewParallelStep()
        {
            var enemyA = CreateTestCharacter("enemy_a", "Enemy A");
            var enemyB = CreateTestCharacter("enemy_b", "Enemy B");

            enemyA.TakeDamage(20);

            var firstBatch = (ParallelStep)GetQueuedSteps()[0];
            Assert.IsFalse(firstBatch.HasStarted);
            firstBatch.Start();
            Assert.IsTrue(firstBatch.HasStarted);

            enemyB.TakeDamage(20);

            var steps = GetQueuedSteps();
            Assert.AreEqual(4, steps.Count, "Expected two separate [Deaths Parallel, Finalize Deaths] pairs.");
            Assert.AreEqual(1, GetParallelChildSteps((ParallelStep)steps[0]).Count);
            Assert.AreEqual(1, GetParallelChildSteps((ParallelStep)steps[2]).Count);
            Assert.AreEqual("Enemy B Die", GetParallelChildSteps((ParallelStep)steps[2])[0].Name);
        }

        [Test]
        public void SafeguardTriggered_ClearsPendingDeathBatchState()
        {
            var enemyA = CreateTestCharacter("enemy_a", "Enemy A");
            var enemyB = CreateTestCharacter("enemy_b", "Enemy B");

            enemyA.TakeDamage(20);

            var triggerMethod = typeof(AnimationQueueProcessor).GetMethod(
                "TriggerSafeguard",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(triggerMethod);
            triggerMethod.Invoke(_queue, new object[] { SafeguardType.QueueCap });

            Assert.AreEqual(0, GetQueuedSteps().Count);

            enemyB.TakeDamage(20);

            var steps = GetQueuedSteps();
            Assert.AreEqual(2, steps.Count, "New death after safeguard should enqueue cleanly into a fresh ParallelStep.");
            var deathChildren = GetParallelChildSteps((ParallelStep)steps[0]);
            Assert.AreEqual(1, deathChildren.Count);
            Assert.AreEqual("Enemy B Die", deathChildren[0].Name);
        }
    }
}
