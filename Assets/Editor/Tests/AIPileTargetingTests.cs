using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Nevergreen.Combat;
using Nevergreen.Combat.AI;
using Nevergreen.Combat.AI.Nodes;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class AIPileTargetingTests
    {
        private GameObject _battleGo;
        private BattleSystem _battleSystem;
        private CombatCharacter _brainChar;
        private AIBrain _brain;

        [SetUp]
        public void Setup()
        {
            _battleGo = new GameObject("BattleSystem");
            _battleSystem = _battleGo.AddComponent<BattleSystem>();

            _brainChar = CombatTestHelper.CreateCombatCharacter("enemy_1", Team.Enemy, 1, maxHP: 100);
            _brain = _brainChar.gameObject.GetComponent<AIBrain>();
            if (_brain == null) _brain = _brainChar.gameObject.AddComponent<AIBrain>();
        }

        [TearDown]
        public void Teardown()
        {
            Object.DestroyImmediate(_battleGo);
            if (_brainChar != null && _brainChar.gameObject != null)
            {
                Object.DestroyImmediate(_brainChar.gameObject);
            }
        }

        private void SetPlayerTeam(List<CombatCharacter> team)
        {
            typeof(BattleSystem).GetField("_playerTeam", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(_battleSystem, team);
        }

        private void SetEnemyTeam(List<CombatCharacter> team)
        {
            typeof(BattleSystem).GetField("_enemyTeam", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(_battleSystem, team);
        }

        [Test]
        public void SimpleTargeting_Random_AvoidsPilesIfAlternativeExists()
        {
            var targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.Random };
            
            var p1 = CombatTestHelper.CreateCombatCharacter("hero", Team.Player, 1, maxHP: 100);
            var p2 = CombatTestHelper.CreateCombatCharacter("pile_1", Team.Player, 2, maxHP: 100);
            p2.state = LifeState.Pile;

            SetPlayerTeam(new List<CombatCharacter> { p1, p2 });
            
            var skill = CombatTestHelper.CreateDamageSkill();
            skill.maxTargets = 1;

            bool success = targeting.TryResolveTargets(_brain, _battleSystem, skill, out var targets);
            
            Assert.IsTrue(success);
            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual(p1, targets[0], "Random targeting should have strictly picked the non-pile character.");

            Object.DestroyImmediate(p1.gameObject);
            Object.DestroyImmediate(p2.gameObject);
        }

        [Test]
        public void SimpleTargeting_Random_TargetsPileIfOnlyPileExists()
        {
            var targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.Random };
            
            var p1 = CombatTestHelper.CreateCombatCharacter("pile_1", Team.Player, 1, maxHP: 100);
            p1.state = LifeState.Pile;

            SetPlayerTeam(new List<CombatCharacter> { p1 });
            
            var skill = CombatTestHelper.CreateDamageSkill();
            skill.maxTargets = 1;

            bool success = targeting.TryResolveTargets(_brain, _battleSystem, skill, out var targets);
            
            Assert.IsTrue(success);
            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual(p1, targets[0], "Random targeting should pick the pile if it's the only available target.");

            Object.DestroyImmediate(p1.gameObject);
        }

        [Test]
        public void SimpleTargeting_LowestHP_AvoidsPiles()
        {
            var targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.LowestHP };
            
            var p1 = CombatTestHelper.CreateCombatCharacter("hero", Team.Player, 1, maxHP: 100);
            var p2 = CombatTestHelper.CreateCombatCharacter("pile_1", Team.Player, 2, maxHP: 100);
            
            p1.currentHP = 80;
            p2.currentHP = 10;
            p2.state = LifeState.Pile;

            SetPlayerTeam(new List<CombatCharacter> { p1, p2 });
            
            var skill = CombatTestHelper.CreateDamageSkill();
            skill.maxTargets = 1;

            bool success = targeting.TryResolveTargets(_brain, _battleSystem, skill, out var targets);
            
            Assert.IsTrue(success);
            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual(p1, targets[0], "LowestHP should avoid the pile (even if it has lower HP) since a non-pile exists.");

            Object.DestroyImmediate(p1.gameObject);
            Object.DestroyImmediate(p2.gameObject);
        }

        [Test]
        public void RandomSkillBehavior_AvoidsPilesIfAlternativeExists()
        {
            var p1 = CombatTestHelper.CreateCombatCharacter("hero", Team.Player, 1, maxHP: 100);
            var p2 = CombatTestHelper.CreateCombatCharacter("pile_1", Team.Player, 2, maxHP: 100);
            p2.state = LifeState.Pile;

            SetPlayerTeam(new List<CombatCharacter> { p1, p2 });

            var skill = CombatTestHelper.CreateDamageSkill();
            skill.maxTargets = 1;
            _brainChar.equippedSkills.Add(skill);

            var behavior = new RandomSkillBehavior();

            bool success = behavior.TryGetDecision(_brain, _battleSystem, out AIDecision decision);
            
            Assert.IsTrue(success);
            Assert.IsFalse(decision.isPass);
            Assert.AreEqual(skill, decision.skill);
            Assert.AreEqual(1, decision.targets.Count);
            Assert.AreEqual(p1, decision.targets[0], "RandomSkillBehavior should strictly pick the non-pile character.");

            Object.DestroyImmediate(p1.gameObject);
            Object.DestroyImmediate(p2.gameObject);
        }

        [Test]
        public void SimpleTargeting_RandomNotSelf_AvoidsPilesIfAlternativeExists()
        {
            var targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.RandomNotSelf };

            _brainChar.rank = 3;
            var aliveAlly = CombatTestHelper.CreateCombatCharacter("infestor_alive", Team.Enemy, 1, maxHP: 100);
            var pileAlly = CombatTestHelper.CreateCombatCharacter("infestor_pile", Team.Enemy, 2, maxHP: 100);
            pileAlly.state = LifeState.Pile;

            SetEnemyTeam(new List<CombatCharacter> { aliveAlly, pileAlly, _brainChar });

            var allySkill = CombatTestHelper.CreateDamageSkill();
            allySkill.targetScope = TargetScope.Allies;
            allySkill.useRanks = new List<int> { 3, 4 };
            allySkill.targetRanks = new List<int> { 1, 2 };
            allySkill.maxTargets = 1;

            for (int i = 0; i < 20; i++)
            {
                bool success = targeting.TryResolveTargets(_brain, _battleSystem, allySkill, out var targets);
                Assert.IsTrue(success);
                Assert.AreEqual(1, targets.Count);
                Assert.AreEqual(aliveAlly, targets[0], "RandomNotSelf should strictly pick the living ally and avoid Piles and Self.");
            }

            Object.DestroyImmediate(aliveAlly.gameObject);
            Object.DestroyImmediate(pileAlly.gameObject);
        }

        [Test]
        public void SimpleTargeting_RandomNotSelf_ReturnsFalseWhenOnlyPilesRemain()
        {
            var targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.RandomNotSelf };

            _brainChar.rank = 3;
            var pile1 = CombatTestHelper.CreateCombatCharacter("infestor_pile_1", Team.Enemy, 1, maxHP: 100);
            var pile2 = CombatTestHelper.CreateCombatCharacter("infestor_pile_2", Team.Enemy, 2, maxHP: 100);
            var backAlly = CombatTestHelper.CreateCombatCharacter("infestor_back", Team.Enemy, 4, maxHP: 100);
            pile1.state = LifeState.Pile;
            pile2.state = LifeState.Pile;

            SetEnemyTeam(new List<CombatCharacter> { pile1, pile2, _brainChar, backAlly });

            var allySkill = CombatTestHelper.CreateDamageSkill();
            allySkill.targetScope = TargetScope.Allies;
            allySkill.useRanks = new List<int> { 3, 4 };
            allySkill.targetRanks = new List<int> { 1, 2 };
            allySkill.maxTargets = 1;

            bool success = targeting.TryResolveTargets(_brain, _battleSystem, allySkill, out var targets);

            Assert.IsFalse(success, "RandomNotSelf should return false when all valid non-self targets in range are Piles.");
            Assert.IsNull(targets);

            Object.DestroyImmediate(pile1.gameObject);
            Object.DestroyImmediate(pile2.gameObject);
            Object.DestroyImmediate(backAlly.gameObject);
        }

        [Test]
        public void RuleBasedBehavior_RandomNotSelf_FallsBackToNextBehaviorWhenOnlyPilesInRange()
        {
            // Mirrors Overmind Gremlin formation: [Pile(R1), Pile(R2), Overmind Gremlin(R3), Infestor(R4)]
            _brainChar.rank = 3;
            var pile1 = CombatTestHelper.CreateCombatCharacter("infestor_pile_1", Team.Enemy, 1, maxHP: 100);
            var pile2 = CombatTestHelper.CreateCombatCharacter("infestor_pile_2", Team.Enemy, 2, maxHP: 100);
            var backAlly = CombatTestHelper.CreateCombatCharacter("infestor_back", Team.Enemy, 4, maxHP: 100);
            var playerHero = CombatTestHelper.CreateCombatCharacter("hero", Team.Player, 1, maxHP: 100);
            pile1.state = LifeState.Pile;
            pile2.state = LifeState.Pile;

            SetEnemyTeam(new List<CombatCharacter> { pile1, pile2, _brainChar, backAlly });
            SetPlayerTeam(new List<CombatCharacter> { playerHero });

            var telepathicLink = CombatTestHelper.CreateDamageSkill();
            telepathicLink.skillId = "telepathic_link";
            telepathicLink.targetScope = TargetScope.Allies;
            telepathicLink.useRanks = new List<int> { 3, 4 };
            telepathicLink.targetRanks = new List<int> { 1, 2 };
            telepathicLink.maxTargets = 1;

            var mindZap = CombatTestHelper.CreateDamageSkill();
            mindZap.skillId = "mind_zap";
            mindZap.targetScope = TargetScope.Enemies;
            mindZap.useRanks = new List<int> { 1, 2, 3, 4 };
            mindZap.targetRanks = new List<int> { 1, 2, 3, 4 };
            mindZap.maxTargets = 1;

            _brainChar.equippedSkills.Add(telepathicLink);
            _brainChar.equippedSkills.Add(mindZap);

            var profile = ScriptableObject.CreateInstance<EnemyAIProfile>();
            profile.behaviors = new List<AIBehaviorNode>
            {
                new RuleBasedBehavior
                {
                    skillToUse = telepathicLink,
                    targeting = new SimpleTargeting { strategy = SimpleTargeting.Strategy.RandomNotSelf },
                    conditions = new List<AIConditionNode>
                    {
                        new TeamCountCondition
                        {
                            targetTeam = TeamCountCondition.TargetTeam.EnemyTeam,
                            comparison = TeamCountCondition.ComparisonOp.GreaterThanOrEqual,
                            targetCount = 2
                        }
                    }
                },
                new RandomSkillBehavior
                {
                    excludeSkill = telepathicLink
                }
            };
            _brain.profile = profile;

            AIDecision decision = _brain.EvaluateTurn(_battleSystem);

            Assert.IsFalse(decision.isPass, "AI should fall back to the next behavior instead of passing.");
            Assert.AreEqual(mindZap, decision.skill, "AI should skip Telepathic Link when only Piles are in range and fall back to Mind Zap.");
            Assert.AreEqual(1, decision.targets.Count);
            Assert.AreEqual(playerHero, decision.targets[0]);

            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(pile1.gameObject);
            Object.DestroyImmediate(pile2.gameObject);
            Object.DestroyImmediate(backAlly.gameObject);
            Object.DestroyImmediate(playerHero.gameObject);
        }
    }
}
