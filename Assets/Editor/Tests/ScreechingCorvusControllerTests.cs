using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class ScreechingCorvusControllerTests
    {
        private GameObject _battleGo;
        private BattleSystem _battleSystem;
        private CombatCharacter _corvus;
        private ScreechingCorvusController _controller;
        private readonly List<GameObject> _trackedObjects = new List<GameObject>();

        private SkillData _takeFlightSkill;
        private SkillData _enemyTargetSkill;

        private int _resolvedCount;
        private SkillData _lastResolvedSkill;
        private List<CombatCharacter> _lastResolvedTargets;

        [SetUp]
        public void Setup()
        {
            CombatTestHelper.InitializeTestDatabase();

            _battleGo = new GameObject("BattleSystem");
            _battleSystem = _battleGo.AddComponent<BattleSystem>();
            _trackedObjects.Add(_battleGo);

            _corvus = CombatTestHelper.CreateCombatCharacter("screeching_corvus", Team.Enemy, 1, maxHP: 500, attack: 60);
            _controller = _corvus.gameObject.AddComponent<ScreechingCorvusController>();
            _trackedObjects.Add(_corvus.gameObject);

            typeof(BattleSystem).GetField("_rng", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_battleSystem, CombatTestHelper.CreateFixedRng());

            _takeFlightSkill = CreateSelfSkill("screeching_corvus_take_flight", "Take Flight");
            _enemyTargetSkill = CreateEnemySkill("test_enemy_attack", "Test Attack");

            _controller.autoActionSkill = _takeFlightSkill;
            _controller.autoActionRoundInterval = 3;
            _controller.executeOnBattleStart = true;

            // In Edit Mode, Awake() does not run automatically for dynamically added components
            typeof(ScreechingCorvusController).GetField("_self", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_controller, _corvus);
            typeof(ScreechingCorvusController).GetField("_battleSystem", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_controller, _battleSystem);

            _resolvedCount = 0;
            _lastResolvedSkill = null;
            _lastResolvedTargets = null;
            _battleSystem.OnActionResolved += OnActionResolved;
        }

        [TearDown]
        public void Teardown()
        {
            if (_battleSystem != null)
            {
                _battleSystem.OnActionResolved -= OnActionResolved;
            }

            foreach (var go in _trackedObjects)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _trackedObjects.Clear();

            SafeDestroyAsset(_takeFlightSkill);
            SafeDestroyAsset(_enemyTargetSkill);

            CombatTestHelper.CleanupTestDatabase();
        }

        private void OnActionResolved(CombatCharacter user, SkillData skill, SkillContext context)
        {
            if (user == _corvus)
            {
                _resolvedCount++;
                _lastResolvedSkill = skill;
                _lastResolvedTargets = context?.targets;
            }
        }

        private void SetPlayerTeam(List<CombatCharacter> team)
        {
            typeof(BattleSystem).GetField("_playerTeam", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_battleSystem, team);
        }

        private void SetEnemyTeam(List<CombatCharacter> team)
        {
            typeof(BattleSystem).GetField("_enemyTeam", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_battleSystem, team);
        }

        private SkillData CreateSelfSkill(string id, string name)
        {
            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.skillId = id;
            skill.displayName = name;
            skill.targetScope = TargetScope.Self;
            skill.useRanks = new List<int> { 1, 2, 3, 4 };
            skill.targetRanks = new List<int> { 1, 2, 3, 4 };
            skill.maxTargets = 1;
            skill.hitCount = 1;
            skill.maxUsesPerBattle = -1;
            skill.modifier = new SkillModifier();
            skill.effects = new List<ISkillEffect>();
            return skill;
        }

        private SkillData CreateEnemySkill(string id, string name)
        {
            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.skillId = id;
            skill.displayName = name;
            skill.targetScope = TargetScope.Enemies;
            skill.useRanks = new List<int> { 1, 2, 3, 4 };
            skill.targetRanks = new List<int> { 1, 2, 3, 4 };
            skill.maxTargets = 1;
            skill.hitCount = 1;
            skill.maxUsesPerBattle = -1;
            skill.modifier = new SkillModifier();
            skill.effects = new List<ISkillEffect>();
            return skill;
        }

        private CombatCharacter CreateTrackedCharacter(string id, Team team, int rank, int maxHP = 100)
        {
            var cc = CombatTestHelper.CreateCombatCharacter(id, team, rank, maxHP: maxHP);
            _trackedObjects.Add(cc.gameObject);
            return cc;
        }

        private static void SafeDestroyAsset(Object obj)
        {
            if (obj != null && !UnityEditor.EditorUtility.IsPersistent(obj))
                Object.DestroyImmediate(obj);
        }

        private void InvokeBattleStarted()
        {
            var method = typeof(ScreechingCorvusController).GetMethod("HandleBattleStarted",
                BindingFlags.NonPublic | BindingFlags.Instance);
            method.Invoke(_controller, null);
        }

        private void InvokeRoundStarted(int roundNumber)
        {
            var method = typeof(ScreechingCorvusController).GetMethod("HandleRoundStarted",
                BindingFlags.NonPublic | BindingFlags.Instance);
            method.Invoke(_controller, new object[] { roundNumber });
        }

        [Test]
        public void Controller_ExecutesAutoAction_OnBattleStarted()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            InvokeBattleStarted();

            Assert.AreEqual(1, _resolvedCount, "Auto action should execute once at battle start.");
            Assert.AreEqual(_takeFlightSkill, _lastResolvedSkill);
            Assert.IsNotNull(_lastResolvedTargets);
            Assert.AreEqual(1, _lastResolvedTargets.Count);
            Assert.AreEqual(_corvus, _lastResolvedTargets[0], "Self-targeting skill should target Corvus.");
        }

        [Test]
        public void Controller_SkipsBattleStart_WhenExecuteOnBattleStartIsFalse()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _controller.executeOnBattleStart = false;

            InvokeBattleStarted();

            Assert.AreEqual(0, _resolvedCount, "Auto action should not execute at battle start when disabled.");
        }

        [Test]
        public void Controller_ExecutesAutoAction_OnCorrectRounds()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _controller.autoActionRoundInterval = 3;

            InvokeRoundStarted(1); // Skipped (handled by HandleBattleStarted)
            InvokeRoundStarted(2);
            InvokeRoundStarted(3);
            Assert.AreEqual(0, _resolvedCount, "Should not execute on rounds 1, 2, or 3.");

            InvokeRoundStarted(4); // Execute #1
            Assert.AreEqual(1, _resolvedCount, "Should execute on round 4.");

            InvokeRoundStarted(5);
            InvokeRoundStarted(6);
            Assert.AreEqual(1, _resolvedCount, "Should not execute on rounds 5 or 6.");

            InvokeRoundStarted(7); // Execute #2
            Assert.AreEqual(2, _resolvedCount, "Should execute on round 7.");

            InvokeRoundStarted(10); // Execute #3
            Assert.AreEqual(3, _resolvedCount, "Should execute on round 10.");
        }

        [Test]
        public void Controller_DoesNotExecute_WhenDead()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _corvus.state = LifeState.Destroyed;

            InvokeBattleStarted();
            InvokeRoundStarted(4);

            Assert.AreEqual(0, _resolvedCount, "Dead Corvus should not execute auto action.");
        }

        [Test]
        public void Controller_DoesNotExecute_WhenSkillIsNull()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _controller.autoActionSkill = null;

            Assert.DoesNotThrow(() =>
            {
                InvokeBattleStarted();
                InvokeRoundStarted(4);
            });
            Assert.AreEqual(0, _resolvedCount);
        }

        [Test]
        public void Controller_SkipsCleanly_WhenNoValidTargets()
        {
            SetPlayerTeam(new List<CombatCharacter>());
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _controller.autoActionSkill = _enemyTargetSkill;

            Assert.DoesNotThrow(() => InvokeBattleStarted());
            Assert.AreEqual(0, _resolvedCount, "Should skip without executing when no valid targets exist.");
        }

        [Test]
        public void Controller_DoesNotThrow_WhenIntervalIsZeroOrNegative()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _corvus });

            _controller.autoActionRoundInterval = 0;
            Assert.DoesNotThrow(() => InvokeRoundStarted(4));

            _controller.autoActionRoundInterval = -2;
            Assert.DoesNotThrow(() => InvokeRoundStarted(4));

            Assert.AreEqual(0, _resolvedCount);
        }
    }
}
