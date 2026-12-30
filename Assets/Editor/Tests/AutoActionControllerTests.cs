using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class AutoActionControllerTests
    {
        private GameObject _battleGo;
        private BattleSystem _battleSystem;
        private CombatCharacter _owner;
        private AutoActionController _controller;
        private readonly List<GameObject> _trackedObjects = new List<GameObject>();

        private SkillData _takeFlightSkill;
        private SkillData _secondSkill;
        private SkillData _enemyTargetSkill;

        private readonly List<SkillData> _resolvedSkills = new List<SkillData>();
        private List<CombatCharacter> _lastResolvedTargets;
        private bool _killOwnerOnNextResolve;

        [SetUp]
        public void Setup()
        {
            CombatTestHelper.InitializeTestDatabase();

            _battleGo = new GameObject("BattleSystem");
            _battleSystem = _battleGo.AddComponent<BattleSystem>();
            _trackedObjects.Add(_battleGo);

            _owner = CombatTestHelper.CreateCombatCharacter("screeching_corvus", Team.Enemy, 1, maxHP: 500, attack: 60);
            _controller = _owner.gameObject.AddComponent<AutoActionController>();
            _trackedObjects.Add(_owner.gameObject);

            typeof(BattleSystem).GetField("_rng", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_battleSystem, CombatTestHelper.CreateFixedRng());

            _takeFlightSkill = CreateSelfSkill("screeching_corvus_take_flight", "Take Flight");
            _secondSkill = CreateSelfSkill("test_second_auto_skill", "Second Auto Skill");
            _enemyTargetSkill = CreateEnemySkill("test_enemy_attack", "Test Attack");

            // In Edit Mode, Awake() does not run automatically for dynamically added components
            typeof(AutoActionController).GetField("_self", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_controller, _owner);
            typeof(AutoActionController).GetField("_battleSystem", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_controller, _battleSystem);

            _resolvedSkills.Clear();
            _lastResolvedTargets = null;
            _killOwnerOnNextResolve = false;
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
            SafeDestroyAsset(_secondSkill);
            SafeDestroyAsset(_enemyTargetSkill);

            CombatTestHelper.CleanupTestDatabase();
        }

        private void OnActionResolved(CombatCharacter user, SkillData skill, SkillContext context)
        {
            if (user == _owner)
            {
                _resolvedSkills.Add(skill);
                _lastResolvedTargets = context?.targets;

                if (_killOwnerOnNextResolve)
                {
                    _killOwnerOnNextResolve = false;
                    _owner.state = LifeState.Dying;
                }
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
            var method = typeof(AutoActionController).GetMethod("HandleBattleStarted",
                BindingFlags.NonPublic | BindingFlags.Instance);
            method.Invoke(_controller, null);
        }

        private void InvokeRoundStarted(int roundNumber)
        {
            var method = typeof(AutoActionController).GetMethod("HandleRoundStarted",
                BindingFlags.NonPublic | BindingFlags.Instance);
            method.Invoke(_controller, new object[] { roundNumber });
        }

        private void InvokeRoundEnded(int roundNumber)
        {
            var method = typeof(AutoActionController).GetMethod("HandleRoundEnded",
                BindingFlags.NonPublic | BindingFlags.Instance);
            method.Invoke(_controller, new object[] { roundNumber });
        }

        // ===================================================================
        // Pure ShouldFire Tests
        // ===================================================================

        [TestCase(AutoActionTrigger.RoundStart, 1, 1, 1, ExpectedResult = true)]
        [TestCase(AutoActionTrigger.RoundStart, 3, 2, 1, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundStart, 3, 2, 2, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundStart, 3, 2, 3, ExpectedResult = true)]
        [TestCase(AutoActionTrigger.RoundStart, 3, 2, 4, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundStart, 3, 2, 5, ExpectedResult = true)]
        [TestCase(AutoActionTrigger.RoundEnd, 2, 3, 1, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundEnd, 2, 3, 2, ExpectedResult = true)]
        [TestCase(AutoActionTrigger.RoundEnd, 2, 3, 5, ExpectedResult = true)]
        [TestCase(AutoActionTrigger.RoundEnd, 2, 3, 4, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundStart, 1, 0, 1, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.RoundStart, 1, -2, 3, ExpectedResult = false)]
        [TestCase(AutoActionTrigger.BattleStart, 1, 1, 1, ExpectedResult = false)]
        public bool ShouldFire_EvaluatesScheduleCorrectly(
            AutoActionTrigger trigger, int startRound, int roundInterval, int roundNumber)
        {
            var entry = new AutoActionEntry
            {
                trigger = trigger,
                startRound = startRound,
                roundInterval = roundInterval
            };

            return AutoActionController.ShouldFire(entry, roundNumber);
        }

        // ===================================================================
        // Carried-Over Behavior Tests
        // ===================================================================

        [Test]
        public void Controller_ExecutesBattleStartEntry_AndTargetsSelf()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.BattleStart
            });

            InvokeBattleStarted();

            Assert.AreEqual(1, _resolvedSkills.Count);
            Assert.AreEqual(_takeFlightSkill, _resolvedSkills[0]);
            Assert.IsNotNull(_lastResolvedTargets);
            Assert.AreEqual(1, _lastResolvedTargets.Count);
            Assert.AreEqual(_owner, _lastResolvedTargets[0]);
        }

        [Test]
        public void Controller_CorvusConfig_FiresAtBattleStartAndRounds3_5_7_9()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.BattleStart
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 3,
                roundInterval = 2
            });

            InvokeBattleStarted();
            Assert.AreEqual(1, _resolvedSkills.Count, "Should fire at battle start.");

            InvokeRoundStarted(1);
            InvokeRoundStarted(2);
            Assert.AreEqual(1, _resolvedSkills.Count, "Should not fire on rounds 1 or 2.");

            InvokeRoundStarted(3);
            Assert.AreEqual(2, _resolvedSkills.Count, "Should fire on round 3.");

            InvokeRoundStarted(4);
            Assert.AreEqual(2, _resolvedSkills.Count, "Should not fire on round 4.");

            InvokeRoundStarted(5);
            Assert.AreEqual(3, _resolvedSkills.Count, "Should fire on round 5.");

            InvokeRoundStarted(6);
            InvokeRoundStarted(7);
            Assert.AreEqual(4, _resolvedSkills.Count, "Should fire on round 7.");

            InvokeRoundStarted(8);
            InvokeRoundStarted(9);
            Assert.AreEqual(5, _resolvedSkills.Count, "Should fire on round 9.");
        }

        [Test]
        public void Controller_DoesNotExecute_WhenDead()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry { skill = _takeFlightSkill, trigger = AutoActionTrigger.BattleStart });
            _controller.autoActions.Add(new AutoActionEntry { skill = _takeFlightSkill, trigger = AutoActionTrigger.RoundStart, startRound = 1, roundInterval = 1 });
            _controller.autoActions.Add(new AutoActionEntry { skill = _takeFlightSkill, trigger = AutoActionTrigger.RoundEnd, startRound = 1, roundInterval = 1 });

            _owner.state = LifeState.Destroyed;

            InvokeBattleStarted();
            InvokeRoundStarted(1);
            InvokeRoundEnded(1);

            Assert.AreEqual(0, _resolvedSkills.Count);
        }

        [Test]
        public void Controller_DoesNotThrow_WhenSkillIsNull()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry { skill = null, trigger = AutoActionTrigger.BattleStart });
            _controller.autoActions.Add(new AutoActionEntry { skill = null, trigger = AutoActionTrigger.RoundStart, startRound = 1, roundInterval = 1 });
            _controller.autoActions.Add(new AutoActionEntry { skill = null, trigger = AutoActionTrigger.RoundEnd, startRound = 1, roundInterval = 1 });

            Assert.DoesNotThrow(() =>
            {
                InvokeBattleStarted();
                InvokeRoundStarted(1);
                InvokeRoundEnded(1);
            });
            Assert.AreEqual(0, _resolvedSkills.Count);
        }

        [Test]
        public void Controller_SkipsCleanly_WhenNoValidTargets()
        {
            SetPlayerTeam(new List<CombatCharacter>());
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _enemyTargetSkill,
                trigger = AutoActionTrigger.BattleStart
            });

            Assert.DoesNotThrow(() => InvokeBattleStarted());
            Assert.AreEqual(0, _resolvedSkills.Count);
        }

        [Test]
        public void Controller_DoesNotThrow_WhenIntervalIsZeroOrNegative()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 0
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundEnd,
                startRound = 1,
                roundInterval = -3
            });

            Assert.DoesNotThrow(() =>
            {
                InvokeRoundStarted(1);
                InvokeRoundEnded(1);
            });
            Assert.AreEqual(0, _resolvedSkills.Count);
        }

        // ===================================================================
        // New Multi-Action & RoundEnd Tests
        // ===================================================================

        [Test]
        public void Controller_RoundEndEntry_FiresOnlyOnRoundEnded()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundEnd,
                startRound = 2,
                roundInterval = 2
            });

            InvokeBattleStarted();
            InvokeRoundStarted(2);
            Assert.AreEqual(0, _resolvedSkills.Count, "RoundEnd entry must not fire on BattleStart or RoundStart.");

            InvokeRoundEnded(1);
            Assert.AreEqual(0, _resolvedSkills.Count, "Should not fire before startRound.");

            InvokeRoundEnded(2);
            Assert.AreEqual(1, _resolvedSkills.Count, "Should fire on round 2 end.");

            InvokeRoundEnded(3);
            Assert.AreEqual(1, _resolvedSkills.Count, "Should not fire on round 3 end.");

            InvokeRoundEnded(4);
            Assert.AreEqual(2, _resolvedSkills.Count, "Should fire on round 4 end.");
        }

        [Test]
        public void Controller_MultipleEntriesOnSameTrigger_ExecuteInListOrder()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundEnd,
                startRound = 1,
                roundInterval = 1
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _secondSkill,
                trigger = AutoActionTrigger.RoundEnd,
                startRound = 1,
                roundInterval = 1
            });

            InvokeRoundEnded(1);

            Assert.AreEqual(2, _resolvedSkills.Count);
            Assert.AreEqual(_takeFlightSkill, _resolvedSkills[0]);
            Assert.AreEqual(_secondSkill, _resolvedSkills[1]);
        }

        [Test]
        public void Controller_MixedTriggersInSameRound_FireOnlyForOwnEvent()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 1
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _secondSkill,
                trigger = AutoActionTrigger.RoundEnd,
                startRound = 1,
                roundInterval = 1
            });

            InvokeRoundStarted(1);
            Assert.AreEqual(1, _resolvedSkills.Count);
            Assert.AreEqual(_takeFlightSkill, _resolvedSkills[0]);

            InvokeRoundEnded(1);
            Assert.AreEqual(2, _resolvedSkills.Count);
            Assert.AreEqual(_secondSkill, _resolvedSkills[1]);
        }

        [Test]
        public void Controller_OwnerDiesMidList_SkipsRemainingEntries()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 1
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _secondSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 1
            });

            _killOwnerOnNextResolve = true;

            InvokeRoundStarted(1);

            Assert.AreEqual(1, _resolvedSkills.Count, "Remaining entries should be skipped after owner dies.");
            Assert.AreEqual(_takeFlightSkill, _resolvedSkills[0]);
        }

        // ===================================================================
        // Sequential Banner + Animation Playback Tests (SkillExecutor Queue)
        // ===================================================================

        private sealed class RecordingPresenter : ICombatPresenter
        {
            private readonly AnimationQueueProcessor _queue;
            private readonly List<string> _timeline;

            public RecordingPresenter(AnimationQueueProcessor queue, List<string> timeline)
            {
                _queue = queue;
                _timeline = timeline;
            }

            public void Present(SkillExecutionReport report, System.Action onUiBatchOpen = null)
            {
                onUiBatchOpen?.Invoke();
                string skillName = report.Skill.DisplayName;
                _queue.Enqueue(new ActionStep($"Anim:{skillName}", () => _timeline.Add($"Anim:{skillName}")));
            }
        }

        private (SkillExecutor executor, AnimationQueueProcessor queue, EnemySkillBanner banner, List<string> timeline)
            CreateQueuedPresentationHarness()
        {
            var queueGo = new GameObject("AnimQueue");
            var queue = queueGo.AddComponent<AnimationQueueProcessor>();
            _trackedObjects.Add(queueGo);

            var bannerGo = new GameObject("EnemySkillBanner");
            var banner = bannerGo.AddComponent<EnemySkillBanner>();
            typeof(EnemySkillBanner).GetField("_appearDuration", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(banner, 0f);
            _trackedObjects.Add(bannerGo);

            var timeline = new List<string>();
            queue.OnAnimationFinished += (step, _) =>
            {
                if (step.Name.EndsWith("Skill Banner Show"))
                {
                    timeline.Add("Banner");
                }
            };

            var presenter = new RecordingPresenter(queue, timeline);
            var executor = new SkillExecutor();
            executor.Initialize(queue, banner, _battleSystem, recorder: null, presenter: presenter);

            // Initialize BattleSystem managers first so EnsureManagersInitialized() doesn't overwrite _skillExecutor
            _battleSystem.animationQueue = queue;
            typeof(BattleSystem).GetMethod("EnsureManagersInitialized", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(_battleSystem, null);
            typeof(BattleSystem).GetField("_skillExecutor", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(_battleSystem, executor);

            return (executor, queue, banner, timeline);
        }

        private static void PumpAnimationQueue(AnimationQueueProcessor queue, int maxSteps = 50)
        {
            var updateMethod = typeof(AnimationQueueProcessor).GetMethod("Update",
                BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < maxSteps && queue.IsBusy; i++)
            {
                updateMethod.Invoke(queue, null);
            }
        }

        [Test]
        public void QueueEnemySkill_BackToBackAutoActions_PlayBannerThenAnimationSequentially()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            var (_, queue, _, timeline) = CreateQueuedPresentationHarness();

            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _takeFlightSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 1
            });
            _controller.autoActions.Add(new AutoActionEntry
            {
                skill = _secondSkill,
                trigger = AutoActionTrigger.RoundStart,
                startRound = 1,
                roundInterval = 1
            });

            InvokeRoundStarted(1);
            PumpAnimationQueue(queue);

            Assert.IsFalse(queue.IsBusy, "Animation queue should drain completely.");
            CollectionAssert.AreEqual(
                new[]
                {
                    "Banner",
                    "Anim:Take Flight",
                    "Banner",
                    "Anim:Second Auto Skill"
                },
                timeline,
                "Each auto action must finish its banner and animation before the next banner starts.");
        }

        [Test]
        public void QueueEnemySkill_PendingSkillSkipped_WhenUserDiesDuringFirstSkill()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            var (executor, queue, _, timeline) = CreateQueuedPresentationHarness();
            executor.OnActionResolved += (user, skill, ctx) =>
            {
                if (user == _owner && skill == _takeFlightSkill)
                {
                    _owner.state = LifeState.Dying;
                }
            };

            var rng = CombatTestHelper.CreateFixedRng();
            executor.QueueEnemySkill(_owner, _takeFlightSkill, new List<CombatCharacter> { _owner }, rng);
            executor.QueueEnemySkill(_owner, _secondSkill, new List<CombatCharacter> { _owner }, rng);

            PumpAnimationQueue(queue);

            Assert.IsFalse(queue.IsBusy);
            CollectionAssert.AreEqual(
                new[] { "Banner", "Anim:Take Flight" },
                timeline,
                "Second pending skill banner and animation should be skipped when user dies during first skill.");
        }

        [Test]
        public void QueueEnemySkill_SafeguardClearsPendingQueue_AndAllowsSubsequentSkills()
        {
            var p1 = CreateTrackedCharacter("p1", Team.Player, 1);
            SetPlayerTeam(new List<CombatCharacter> { p1 });
            SetEnemyTeam(new List<CombatCharacter> { _owner });

            var (executor, queue, _, timeline) = CreateQueuedPresentationHarness();
            var rng = CombatTestHelper.CreateFixedRng();

            executor.QueueEnemySkill(_owner, _takeFlightSkill, new List<CombatCharacter> { _owner }, rng);
            executor.QueueEnemySkill(_owner, _secondSkill, new List<CombatCharacter> { _owner }, rng);

            // Simulate animation queue safeguard clearing active work
            var triggerSafeguard = typeof(AnimationQueueProcessor).GetMethod("TriggerSafeguard",
                BindingFlags.NonPublic | BindingFlags.Instance);
            triggerSafeguard.Invoke(queue, new object[] { SafeguardType.QueueCap });

            PumpAnimationQueue(queue);
            Assert.AreEqual(0, timeline.Count, "Safeguard should clear both active and pending skills.");

            // Subsequent skill should still execute normally (not stuck with _isProcessingEnemySkill = true)
            executor.QueueEnemySkill(_owner, _secondSkill, new List<CombatCharacter> { _owner }, rng);
            PumpAnimationQueue(queue);

            CollectionAssert.AreEqual(
                new[] { "Banner", "Anim:Second Auto Skill" },
                timeline,
                "Queue should recover cleanly after safeguard reset.");
        }
    }
}

