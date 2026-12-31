using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nevergreen.UI
{
    /// <summary>
    /// Persistent singleton that coordinates AnimatorController-driven fade animations across scene transitions.
    /// Uses whichever <see cref="SceneTransitionOverlay"/> is registered by the active scene,
    /// defers scene loading until fade-out completes, and automatically plays fade-in once loaded.
    /// </summary>
    public class SceneTransitionManager : MonoBehaviour
    {
        public static SceneTransitionManager Instance;

        private SceneTransitionOverlay _activeOverlay;
        private bool _isFading;

        /// <summary>True while a fade-out, scene load, or fade-in is in progress.</summary>
        public static bool IsFading => Instance != null && Instance._isFading;

        /// <summary>Fired whenever a fade-in animation finishes.</summary>
        public static event Action OnFadeInComplete;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (Application.isPlaying && transform.parent == null)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Called by <see cref="SceneTransitionOverlay"/> when it becomes active in a scene.
        /// If a transition is currently in progress, immediately snaps the new overlay opaque
        /// to prevent a single-frame flash before fade-in begins.
        /// </summary>
        public static void RegisterOverlay(SceneTransitionOverlay overlay)
        {
            if (overlay == null || Instance == null) return;

            Instance._activeOverlay = overlay;

            if (Instance._isFading)
            {
                overlay.SnapOpaque();
            }
        }

        /// <summary>Called by <see cref="SceneTransitionOverlay"/> when it is disabled or destroyed.</summary>
        public static void UnregisterOverlay(SceneTransitionOverlay overlay)
        {
            if (Instance != null && Instance._activeOverlay == overlay)
            {
                Instance._activeOverlay = null;
            }
        }

        /// <summary>
        /// Fades out on the current scene's overlay, waits for fade-out to finish,
        /// loads <paramref name="sceneName"/>, and automatically fades in on the new scene's overlay.
        /// Ignored if a transition is already running.
        /// </summary>
        public static void LoadScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("[SceneTransitionManager] LoadScene called with null or empty scene name.");
                return;
            }

            if (Instance == null)
            {
                Debug.LogWarning("[SceneTransitionManager] No instance in scene. Loading scene directly.");
                SceneManager.LoadScene(sceneName);
                return;
            }

            if (Instance._isFading)
            {
                return;
            }

            Instance.StartCoroutine(Instance.LoadSceneRoutine(sceneName));
        }

        /// <summary>
        /// Yields until any active scene transition / fade-in completes.
        /// Returns immediately if no transition is currently running.
        /// </summary>
        public static IEnumerator WaitForFadeIn()
        {
            while (IsFading)
            {
                yield return null;
            }
        }

        /// <summary>Plays the fade-out animation and holds the blocked overlay.</summary>
        public static IEnumerator FadeOut()
        {
            if (Instance == null) yield break;
            yield return Instance.FadeOutRoutine();
        }

        /// <summary>Plays the fade-in animation, unblocks input, and fires <see cref="OnFadeInComplete"/>.</summary>
        public static IEnumerator FadeIn()
        {
            if (Instance == null) yield break;
            yield return Instance.FadeInRoutine();
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            if (_isFading)
            {
                yield break;
            }

            _isFading = true;
            _activeOverlay?.SetInputBlocked(true);

            yield return PlayState(_activeOverlay != null ? _activeOverlay.FadeOutStateName : null);

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op != null)
            {
                while (!op.isDone)
                {
                    yield return null;
                }
            }

            // By now the destination scene's SceneTransitionOverlay has registered itself in Awake/OnEnable.
            _activeOverlay?.SetInputBlocked(true);
            yield return PlayState(_activeOverlay != null ? _activeOverlay.FadeInStateName : null);

            _activeOverlay?.SetInputBlocked(false);
            _isFading = false;
            OnFadeInComplete?.Invoke();
        }

        private IEnumerator FadeOutRoutine()
        {
            _isFading = true;
            _activeOverlay?.SetInputBlocked(true);
            yield return PlayState(_activeOverlay != null ? _activeOverlay.FadeOutStateName : null);
            _isFading = false;
        }

        private IEnumerator FadeInRoutine()
        {
            _isFading = true;
            _activeOverlay?.SetInputBlocked(true);
            yield return PlayState(_activeOverlay != null ? _activeOverlay.FadeInStateName : null);
            _activeOverlay?.SetInputBlocked(false);
            _isFading = false;
            OnFadeInComplete?.Invoke();
        }

        private IEnumerator PlayState(string stateName)
        {
            var animator = _activeOverlay != null ? _activeOverlay.Animator : null;
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
            {
                Debug.LogWarning($"[SceneTransitionManager] Active overlay, AnimatorController, or state '{stateName}' is missing. Skipping fade.");
                yield break;
            }

            animator.Play(stateName, 0, 0f);
            animator.Update(0f);

            float duration = animator.GetCurrentAnimatorStateInfo(0).length;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
        }
    }
}
