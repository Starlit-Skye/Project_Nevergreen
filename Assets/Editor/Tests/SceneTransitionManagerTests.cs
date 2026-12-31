using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using Nevergreen.Combat;
using Nevergreen.Prototype;
using Nevergreen.UI;

namespace Nevergreen.Tests
{
    public class SceneTransitionManagerTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();
        private float _savedTimeScale;

        [SetUp]
        public void SetUp()
        {
            _savedTimeScale = Time.timeScale;
            ResetSingleton();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _savedTimeScale;
            ResetSingleton();

            foreach (var obj in _createdObjects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _createdObjects.Clear();
        }

        private static void ResetSingleton()
        {
            if (SceneTransitionManager.Instance != null)
            {
                Object.DestroyImmediate(SceneTransitionManager.Instance.gameObject);
                SceneTransitionManager.Instance = null;
            }

            var eventField = typeof(SceneTransitionManager).GetField("OnFadeInComplete", BindingFlags.NonPublic | BindingFlags.Static);
            eventField?.SetValue(null, null);
        }

        private AnimatorController CreateTestController(float outDuration = 0.05f, float inDuration = 0.05f)
        {
            var controller = new AnimatorController();
            controller.AddLayer("Base Layer");
            var stateMachine = controller.layers[0].stateMachine;

            var fadeOutClip = new AnimationClip { name = "FadeOut" };
            fadeOutClip.SetCurve("", typeof(CanvasGroup), "m_Alpha", AnimationCurve.Linear(0f, 0f, outDuration, 1f));
            var fadeOutState = stateMachine.AddState("FadeOut");
            fadeOutState.motion = fadeOutClip;

            var fadeInClip = new AnimationClip { name = "FadeIn" };
            fadeInClip.SetCurve("", typeof(CanvasGroup), "m_Alpha", AnimationCurve.Linear(0f, 1f, inDuration, 0f));
            var fadeInState = stateMachine.AddState("FadeIn");
            fadeInState.motion = fadeInClip;

            _createdObjects.Add(fadeOutClip);
            _createdObjects.Add(fadeInClip);
            _createdObjects.Add(controller);
            return controller;
        }

        private SceneTransitionManager CreateManagerInstance()
        {
            var managerGo = new GameObject("TestSceneTransitionManager");
            var manager = managerGo.AddComponent<SceneTransitionManager>();
            SceneTransitionManager.Instance = manager;
            _createdObjects.Add(managerGo);
            return manager;
        }

        private (SceneTransitionManager manager, SceneTransitionOverlay overlay, CanvasGroup canvasGroup) CreateTestSetup(RuntimeAnimatorController controller = null)
        {
            var manager = CreateManagerInstance();

            var overlayGo = new GameObject("FadeOverlay");
            var canvasGroup = overlayGo.AddComponent<CanvasGroup>();
            var animator = overlayGo.AddComponent<Animator>();
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.runtimeAnimatorController = controller;

            var overlay = overlayGo.AddComponent<SceneTransitionOverlay>();
            typeof(SceneTransitionOverlay)
                .GetField("canvasGroup", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(overlay, canvasGroup);
            typeof(SceneTransitionOverlay)
                .GetField("animator", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(overlay, animator);

            SceneTransitionManager.RegisterOverlay(overlay);
            _createdObjects.Add(overlayGo);

            return (manager, overlay, canvasGroup);
        }

        private static IEnumerator InvokePrivateRoutine(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            return (IEnumerator)method.Invoke(target, args);
        }

        private static bool StepNestedCoroutine(Stack<IEnumerator> stack)
        {
            while (stack.Count > 0)
            {
                var current = stack.Peek();
                if (!current.MoveNext())
                {
                    stack.Pop();
                    continue;
                }

                if (current.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                return true;
            }

            return false;
        }

        [Test]
        public void RegisterOverlay_DuringActiveFade_SnapsNewOverlayOpaqueToPreventFlash()
        {
            var manager = CreateManagerInstance();

            typeof(SceneTransitionManager)
                .GetField("_isFading", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(manager, true);

            var overlayGo = new GameObject("NewSceneOverlay");
            var canvasGroup = overlayGo.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            var overlay = overlayGo.AddComponent<SceneTransitionOverlay>();
            typeof(SceneTransitionOverlay)
                .GetField("canvasGroup", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(overlay, canvasGroup);
            _createdObjects.Add(overlayGo);

            SceneTransitionManager.RegisterOverlay(overlay);

            Assert.AreEqual(1f, canvasGroup.alpha, 0.001f);
            Assert.IsTrue(canvasGroup.blocksRaycasts);
        }

        [Test]
        public void FadeOutRoutine_SetsIsFadingAndBlocksInput_ThenClearsIsFading()
        {
            var controller = CreateTestController(outDuration: 0.05f, inDuration: 0.05f);
            var (manager, _, canvasGroup) = CreateTestSetup(controller);

            var stack = new Stack<IEnumerator>();
            stack.Push(InvokePrivateRoutine(manager, "FadeOutRoutine"));

            Assert.IsTrue(StepNestedCoroutine(stack));
            Assert.IsTrue(SceneTransitionManager.IsFading);
            Assert.IsTrue(canvasGroup.blocksRaycasts);

            while (StepNestedCoroutine(stack)) { }

            Assert.IsFalse(SceneTransitionManager.IsFading);
            Assert.IsTrue(canvasGroup.blocksRaycasts, "Overlay should stay raycast-blocked after FadeOut.");
        }

        [Test]
        public void FadeInRoutine_ClearsIsFading_UnblocksInput_AndFiresEvent()
        {
            var controller = CreateTestController(outDuration: 0.05f, inDuration: 0.05f);
            var (manager, _, canvasGroup) = CreateTestSetup(controller);

            bool eventFired = false;
            SceneTransitionManager.OnFadeInComplete += () => eventFired = true;

            var fadeInStack = new Stack<IEnumerator>();
            fadeInStack.Push(InvokePrivateRoutine(manager, "FadeInRoutine"));

            Assert.IsTrue(StepNestedCoroutine(fadeInStack));
            Assert.IsTrue(SceneTransitionManager.IsFading);
            Assert.IsTrue(canvasGroup.blocksRaycasts);
            Assert.IsFalse(eventFired);

            while (StepNestedCoroutine(fadeInStack)) { }

            Assert.IsFalse(SceneTransitionManager.IsFading);
            Assert.IsFalse(canvasGroup.blocksRaycasts);
            Assert.IsTrue(eventFired);
        }

        [Test]
        public void MissingOverlayOrController_FallsBackCleanlyWithoutHanging()
        {
            var (manager, _, _) = CreateTestSetup(controller: null);

            LogAssert.Expect(LogType.Warning, "[SceneTransitionManager] Active overlay, AnimatorController, or state 'FadeOut' is missing. Skipping fade.");
            var outStack = new Stack<IEnumerator>();
            outStack.Push(InvokePrivateRoutine(manager, "FadeOutRoutine"));
            while (StepNestedCoroutine(outStack)) { }
            Assert.IsFalse(SceneTransitionManager.IsFading);

            LogAssert.Expect(LogType.Warning, "[SceneTransitionManager] Active overlay, AnimatorController, or state 'FadeIn' is missing. Skipping fade.");
            var inStack = new Stack<IEnumerator>();
            inStack.Push(InvokePrivateRoutine(manager, "FadeInRoutine"));
            while (StepNestedCoroutine(inStack)) { }
            Assert.IsFalse(SceneTransitionManager.IsFading);
        }

        [Test]
        public void LoadSceneRoutine_DoubleCallGuard_ExitsImmediatelyWhenAlreadyFading()
        {
            var controller = CreateTestController(outDuration: 0.05f, inDuration: 0.05f);
            var (manager, _, _) = CreateTestSetup(controller);

            typeof(SceneTransitionManager)
                .GetField("_isFading", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(manager, true);

            var stack = new Stack<IEnumerator>();
            stack.Push(InvokePrivateRoutine(manager, "LoadSceneRoutine", "MainMenu"));

            Assert.IsFalse(StepNestedCoroutine(stack), "LoadSceneRoutine should exit immediately while already fading.");
        }

        [Test]
        public void CombatSceneBootstrap_DoesNotStartBattleUntilFadeInCompletes()
        {
            var controller = CreateTestController(outDuration: 0.05f, inDuration: 0.05f);
            var (manager, _, _) = CreateTestSetup(controller);

            var battleGo = new GameObject("TestBattleSystem");
            _createdObjects.Add(battleGo);
            var battleSystem = battleGo.AddComponent<BattleSystem>();

            var bootGo = new GameObject("TestBootstrap");
            _createdObjects.Add(bootGo);
            var bootstrap = bootGo.AddComponent<CombatSceneBootstrap>();
            bootstrap.battleSystem = battleSystem;

            bool battleStarted = false;
            battleSystem.OnBattleStarted += () => battleStarted = true;

            var fadeInStack = new Stack<IEnumerator>();
            fadeInStack.Push(InvokePrivateRoutine(manager, "FadeInRoutine"));
            Assert.IsTrue(StepNestedCoroutine(fadeInStack));
            Assert.IsTrue(SceneTransitionManager.IsFading);

            var bootStack = new Stack<IEnumerator>();
            bootStack.Push(InvokePrivateRoutine(bootstrap, "StartBattleAfterFadeIn"));

            while (StepNestedCoroutine(fadeInStack))
            {
                Assert.IsTrue(StepNestedCoroutine(bootStack));
                Assert.IsTrue(SceneTransitionManager.IsFading);
                Assert.IsFalse(battleStarted, "Battle must not start before fade-in completes.");
                Assert.AreEqual(BattleState.Inactive, battleSystem.CurrentState);
            }

            Assert.IsFalse(SceneTransitionManager.IsFading);
            while (StepNestedCoroutine(bootStack)) { }

            Assert.IsTrue(battleStarted, "Battle should start immediately after fade-in completes.");
        }

        [Test]
        public void CombatSceneBootstrap_StartsBattleImmediately_WhenNoFadeIsActive()
        {
            var battleGo = new GameObject("TestBattleSystem");
            _createdObjects.Add(battleGo);
            var battleSystem = battleGo.AddComponent<BattleSystem>();

            var bootGo = new GameObject("TestBootstrap");
            _createdObjects.Add(bootGo);
            var bootstrap = bootGo.AddComponent<CombatSceneBootstrap>();
            bootstrap.battleSystem = battleSystem;

            bool battleStarted = false;
            battleSystem.OnBattleStarted += () => battleStarted = true;

            var bootStack = new Stack<IEnumerator>();
            bootStack.Push(InvokePrivateRoutine(bootstrap, "StartBattleAfterFadeIn"));
            while (StepNestedCoroutine(bootStack)) { }

            Assert.IsTrue(battleStarted, "Battle should start immediately when no scene fade is active.");
        }
    }
}
