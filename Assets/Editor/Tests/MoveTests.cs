using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    public class MoveTests
    {
        private CombatConfig config;
        private System.Random rng;

        [SetUp]
        public void Setup()
        {
            CombatTestHelper.InitializeTestDatabase();
            config = CombatTestHelper.CreateDefaultConfig();
            rng = CombatTestHelper.CreateFixedRng(42);
        }

        [TearDown]
        public void Teardown()
        {
            CombatTestHelper.CleanupTestDatabase();
            if (config != null)
                ScriptableObject.DestroyImmediate(config, true);
        }

        private BattleSystem CreateBattleSystem(List<CombatCharacter> playerTeam, List<CombatCharacter> enemyTeam)
        {
            var bsGo = new GameObject("BS");
            var bs = bsGo.AddComponent<BattleSystem>();

            // Use reflection to set the private fields without starting the Coroutine
            var playerTeamField = typeof(BattleSystem).GetField("_playerTeam", BindingFlags.NonPublic | BindingFlags.Instance);
            playerTeamField.SetValue(bs, playerTeam);

            var enemyTeamField = typeof(BattleSystem).GetField("_enemyTeam", BindingFlags.NonPublic | BindingFlags.Instance);
            enemyTeamField.SetValue(bs, enemyTeam);

            var animQueue = bsGo.AddComponent<AnimationQueueProcessor>();
            bs.animationQueue = animQueue;

            var formationManagerField = typeof(BattleSystem).GetField("_formationManager", BindingFlags.NonPublic | BindingFlags.Instance);
            var formationManager = (FormationManager)formationManagerField.GetValue(bs);
            formationManager.Initialize(animQueue);

            return bs;
        }

        [Test]
        public void ShiftRank_MoveStatusInstance_DisplacesOtherCharacters()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);
            var char3 = CombatTestHelper.CreateCombatCharacter("P3", Team.Player, 3);
            
            var playerTeam = new List<CombatCharacter> { char1, char2, char3 };
            var enemyTeam = new List<CombatCharacter>();

            var bs = CreateBattleSystem(playerTeam, enemyTeam);

            // Create Move Status (Amplitude 1: means move backward 1 rank for player? Wait, amplitude is added to rank.
            // Rank 1 + 1 = Rank 2)
            var moveStatus = new MoveStatusInstance(bs, 1);
            
            // Add status to P1
            char1.AddStatus(moveStatus);

            // Validate that rank was shifted
            Assert.AreEqual(2, char1.rank, "P1 should have moved to rank 2.");
            Assert.AreEqual(1, char2.rank, "P2 should have been shifted to rank 1 to make room.");
            Assert.AreEqual(3, char3.rank, "P3 should remain at rank 3.");

            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(char3.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void ResistanceCheck_SubtractsMoveResist_AndFailsIfBelowChance()
        {
            // Move Resist 300 (e.g. Pile) vs application chance
            var target = CombatTestHelper.CreateCombatCharacter("Target", Team.Enemy, 1, moveResist: 300);
            var attacker = CombatTestHelper.CreateCombatCharacter("Attacker", Team.Player, 1);
            
            var playerTeam = new List<CombatCharacter> { attacker };
            var enemyTeam = new List<CombatCharacter> { target };
            var bs = CreateBattleSystem(playerTeam, enemyTeam);

            // Create Skill Context
            var skill = CombatTestHelper.CreateDamageSkill();
            var ctx = new SkillContext(attacker, skill, enemyTeam, bs, rng);
            ctx.didHit = true; // Assume the attack hit

            // Execute StatusEffect
            var moveEffect = new Nevergreen.Combat.StatusEffect
            {
                statusType = StatusType.Move,
                applicationChance = 100,
                amplitude = 1,
                duration = 0
            };

            moveEffect.Execute(ctx, target);

            // target should NOT have moved (rank should still be 1)
            Assert.AreEqual(1, target.rank, "Target rank should not change because move was resisted.");
            
            // And it should have 0 move statuses
            Assert.AreEqual(0, target.statusEffects.Count, "No move status should be present.");

            Object.DestroyImmediate(target.gameObject);
            Object.DestroyImmediate(attacker.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Clamping_DoesNotExceedMaxRanks()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);
            
            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            // Move by 3 (should clamp to team.Count = 2)
            var moveStatus = new MoveStatusInstance(bs, 3);
            char1.AddStatus(moveStatus);

            Assert.AreEqual(2, char1.rank, "P1 rank should be clamped to 2 (team size).");

            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void InstantExpiration_MoveStatusExpiresImmediately()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            
            var playerTeam = new List<CombatCharacter> { char1 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            var moveStatus = new MoveStatusInstance(bs, 1);
            char1.AddStatus(moveStatus);

            Assert.IsTrue(moveStatus.IsExpired, "MoveStatus should be expired immediately due to 0 duration.");
            Assert.AreEqual(0, char1.statusEffects.Count, "MoveStatus should be removed immediately from the character's status list.");
            
            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }
        [Test]
        public void NegativeAmplitude_MovesForward_DisplacesCorrectly()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);
            var char3 = CombatTestHelper.CreateCombatCharacter("P3", Team.Player, 3);
            
            var playerTeam = new List<CombatCharacter> { char1, char2, char3 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            // Move P3 forward by 2 ranks (amplitude -2)
            var moveStatus = new MoveStatusInstance(bs, -2);
            char3.AddStatus(moveStatus);

            Assert.AreEqual(1, char3.rank, "P3 should have moved to rank 1.");
            Assert.AreEqual(2, char1.rank, "P1 should have been shifted back to rank 2.");
            Assert.AreEqual(3, char2.rank, "P2 should have been shifted back to rank 3.");

            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(char3.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Clamping_DoesNotExceedMinRanks()
        {
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);
            
            var playerTeam = new List<CombatCharacter> { char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            // Move forward by 5 (should clamp to 1)
            var moveStatus = new MoveStatusInstance(bs, -5);
            char2.AddStatus(moveStatus);

            Assert.AreEqual(1, char2.rank, "P2 rank should be clamped to 1.");

            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void NullBattleSystem_FailsGracefully()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            
            // Pass null for BattleSystem
            var moveStatus = new MoveStatusInstance(null, 1);
            
            // Should not throw exception
            Assert.DoesNotThrow(() => char1.AddStatus(moveStatus), "Adding move status with null BattleSystem should not throw.");
            
            // Rank should remain unchanged
            Assert.AreEqual(1, char1.rank, "Rank should not change when BattleSystem is null.");
            
            Object.DestroyImmediate(char1.gameObject);
        }

        [Test]
        public void BugReproduction_SmallTeam_LargeAmplitude()
        {
            // Criteria: 
            // 1. Enemy team only has 3 characters (Ranks 1, 2, 3)
            // 2. Move Status amplitude is 5
            // 3. Move Status is applied to character at rank 1
            
            var e1 = CombatTestHelper.CreateCombatCharacter("E1", Team.Enemy, 1);
            var e2 = CombatTestHelper.CreateCombatCharacter("E2", Team.Enemy, 2);
            var e3 = CombatTestHelper.CreateCombatCharacter("E3", Team.Enemy, 3);
            
            var enemyTeam = new List<CombatCharacter> { e1, e2, e3 };
            var bs = CreateBattleSystem(new List<CombatCharacter>(), enemyTeam);

            // Move E1 (Rank 1) by amplitude 5 -> Rank 6 -> Clamped to team.Count = 3
            var moveStatus = new MoveStatusInstance(bs, 5);
            e1.AddStatus(moveStatus);

            // Expectation: E1 moves to 3, E2 moves to 1, E3 moves to 2
            Assert.AreEqual(3, e1.rank, "E1 should have moved to rank 3.");
            Assert.AreEqual(1, e2.rank, "E2 should have moved to rank 1.");
            Assert.AreEqual(2, e3.rank, "E3 should have moved to rank 2.");

            Object.DestroyImmediate(e1.gameObject);
            Object.DestroyImmediate(e2.gameObject);
            Object.DestroyImmediate(e3.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void Pile_InnateMoveResist_Is300()
        {
            var target = CombatTestHelper.CreateCombatCharacter("Pile", Team.Enemy, 1);
            target.state = LifeState.Pile;

            CombatStats stats = target.GetEffectiveStats();
            Assert.IsTrue(stats.moveResist >= 300, $"Pile should have high move resist. Actual: {stats.moveResist}");
        }

        private List<IAnimationStep> GetParallelChildSteps(ParallelStep parallelStep)
        {
            var stepsField = typeof(ParallelStep).GetField("_steps", BindingFlags.NonPublic | BindingFlags.Instance);
            return (List<IAnimationStep>)stepsField.GetValue(parallelStep);
        }

        private string GetAnimatorStepStateName(AnimatorStep step)
        {
            var stateField = typeof(AnimatorStep).GetField("_stateName", BindingFlags.NonPublic | BindingFlags.Instance);
            return (string)stateField.GetValue(step);
        }

        private void SetupMoveClipsAndAnimator(CombatCharacter character, AnimationClip forwardClip, AnimationClip backwardClip, bool addAnimator = true)
        {
            if (character.characterData == null)
            {
                character.characterData = ScriptableObject.CreateInstance<CharacterData>();
                character.characterData.displayName = character.name;
            }
            character.characterData.moveForwardClip = forwardClip;
            character.characterData.moveBackwardClip = backwardClip;
            if (addAnimator)
            {
                var animProp = typeof(CombatCharacter).GetProperty("animator", BindingFlags.Public | BindingFlags.Instance);
                animProp.SetValue(character, character.gameObject.AddComponent<Animator>());
            }
        }

        private void PreparePlayerTurn(BattleSystem bs, CombatCharacter actor)
        {
            var currentActorProp = typeof(BattleSystem).GetProperty("CurrentActor", BindingFlags.Public | BindingFlags.Instance);
            currentActorProp.SetValue(bs, actor);

            var waitingField = typeof(BattleSystem).GetField("_waitingForPlayerInput", BindingFlags.NonPublic | BindingFlags.Instance);
            waitingField.SetValue(bs, true);
        }

        [Test]
        public void MoveOption_Forward_EnqueuesForwardAnimatorStepForMoverOnly()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);

            var forwardClip = new AnimationClip { name = "AN_move_forward" };
            var backwardClip = new AnimationClip { name = "AN_move_backward" };
            SetupMoveClipsAndAnimator(char1, forwardClip, backwardClip);
            SetupMoveClipsAndAnimator(char2, forwardClip, backwardClip);

            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            IAnimationStep enqueued = null;
            bs.animationQueue.OnAnimationEnqueued += (step, _) => enqueued = step;

            PreparePlayerTurn(bs, char2);
            bs.SubmitMoveAction(char1); // P2 moves forward from rank 2 to rank 1

            Assert.IsInstanceOf<ParallelStep>(enqueued, "Move should enqueue a ParallelStep.");
            var childSteps = GetParallelChildSteps((ParallelStep)enqueued);
            var animSteps = childSteps.OfType<AnimatorStep>().ToList();

            Assert.AreEqual(1, animSteps.Count, "Only the mover should get an AnimatorStep.");
            Assert.AreEqual("Move_P2_anim", animSteps[0].Name);
            Assert.AreEqual("AN_move_forward", GetAnimatorStepStateName(animSteps[0]));

            Object.DestroyImmediate(forwardClip);
            Object.DestroyImmediate(backwardClip);
            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void MoveOption_Backward_EnqueuesBackwardAnimatorStepForMoverOnly()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);

            var forwardClip = new AnimationClip { name = "AN_move_forward" };
            var backwardClip = new AnimationClip { name = "AN_move_backward" };
            SetupMoveClipsAndAnimator(char1, forwardClip, backwardClip);
            SetupMoveClipsAndAnimator(char2, forwardClip, backwardClip);

            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            IAnimationStep enqueued = null;
            bs.animationQueue.OnAnimationEnqueued += (step, _) => enqueued = step;

            PreparePlayerTurn(bs, char1);
            bs.SubmitMoveAction(char2); // P1 moves backward from rank 1 to rank 2

            Assert.IsInstanceOf<ParallelStep>(enqueued, "Move should enqueue a ParallelStep.");
            var childSteps = GetParallelChildSteps((ParallelStep)enqueued);
            var animSteps = childSteps.OfType<AnimatorStep>().ToList();

            Assert.AreEqual(1, animSteps.Count, "Only the mover should get an AnimatorStep.");
            Assert.AreEqual("Move_P1_anim", animSteps[0].Name);
            Assert.AreEqual("AN_move_backward", GetAnimatorStepStateName(animSteps[0]));

            Object.DestroyImmediate(forwardClip);
            Object.DestroyImmediate(backwardClip);
            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void NonMoveOption_StatusAndDefaultExecute_DoesNotEnqueueAnimatorStep()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);

            var forwardClip = new AnimationClip { name = "AN_move_forward" };
            var backwardClip = new AnimationClip { name = "AN_move_backward" };
            SetupMoveClipsAndAnimator(char1, forwardClip, backwardClip);
            SetupMoveClipsAndAnimator(char2, forwardClip, backwardClip);

            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            var enqueuedSteps = new List<IAnimationStep>();
            bs.animationQueue.OnAnimationEnqueued += (step, _) => enqueuedSteps.Add(step);

            // 1. MoveStatusInstance
            char1.AddStatus(new MoveStatusInstance(bs, 1));
            // 2. Direct ExecuteMoveAndShift (default playMoveAnimation = false, e.g. summon / GodEye)
            bs.ExecuteMoveAndShift(char1, 1);
            // 3. ShuffleStatusInstance
            char1.AddStatus(new ShuffleStatusInstance(bs, rng));

            Assert.IsTrue(enqueuedSteps.Count >= 2, "Repositioning should enqueue ParallelSteps.");
            foreach (var step in enqueuedSteps.OfType<ParallelStep>())
            {
                var animSteps = GetParallelChildSteps(step).OfType<AnimatorStep>().ToList();
                Assert.AreEqual(0, animSteps.Count, $"Non-Move-option repositioning '{step.Name}' must not enqueue an AnimatorStep.");
            }

            Object.DestroyImmediate(forwardClip);
            Object.DestroyImmediate(backwardClip);
            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void MoveOption_MissingClip_LogsWarningAndSkipsAnimatorStep()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);
            SetupMoveClipsAndAnimator(char2, null, null, addAnimator: true);

            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            IAnimationStep enqueued = null;
            bs.animationQueue.OnAnimationEnqueued += (step, _) => enqueued = step;

            LogAssert.Expect(LogType.Warning, new Regex("no move forward AnimationClip assigned"));
            PreparePlayerTurn(bs, char2);
            bs.SubmitMoveAction(char1);

            Assert.IsInstanceOf<ParallelStep>(enqueued);
            var animSteps = GetParallelChildSteps((ParallelStep)enqueued).OfType<AnimatorStep>().ToList();
            Assert.AreEqual(0, animSteps.Count, "No AnimatorStep should be enqueued when clip is missing.");

            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }

        [Test]
        public void MoveOption_NullAnimator_SkipsAnimatorStep()
        {
            var char1 = CombatTestHelper.CreateCombatCharacter("P1", Team.Player, 1);
            var char2 = CombatTestHelper.CreateCombatCharacter("P2", Team.Player, 2);

            var forwardClip = new AnimationClip { name = "AN_move_forward" };
            SetupMoveClipsAndAnimator(char2, forwardClip, null, addAnimator: false);

            var playerTeam = new List<CombatCharacter> { char1, char2 };
            var bs = CreateBattleSystem(playerTeam, new List<CombatCharacter>());

            IAnimationStep enqueued = null;
            bs.animationQueue.OnAnimationEnqueued += (step, _) => enqueued = step;

            PreparePlayerTurn(bs, char2);
            bs.SubmitMoveAction(char1);

            Assert.IsInstanceOf<ParallelStep>(enqueued);
            var animSteps = GetParallelChildSteps((ParallelStep)enqueued).OfType<AnimatorStep>().ToList();
            Assert.AreEqual(0, animSteps.Count, "No AnimatorStep should be enqueued when animator is null.");

            Object.DestroyImmediate(forwardClip);
            Object.DestroyImmediate(char1.gameObject);
            Object.DestroyImmediate(char2.gameObject);
            Object.DestroyImmediate(bs.gameObject);
        }
    }
}
