using UnityEngine;

namespace Nevergreen.UI
{
    /// <summary>
    /// Attached to a scene's fade overlay GameObject (which holds the CanvasGroup and Animator).
    /// Reports itself to <see cref="SceneTransitionManager"/> on enable/disable so the persistent
    /// manager always drives the active scene's overlay without broken cross-scene references.
    /// </summary>
    public class SceneTransitionOverlay : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Animator animator;

        [Header("Animator State Names")]
        [SerializeField] private string fadeOutStateName = "FadeOut";
        [SerializeField] private string fadeInStateName = "FadeIn";

        public CanvasGroup CanvasGroup => canvasGroup;
        public Animator Animator => animator;
        public string FadeOutStateName => fadeOutStateName;
        public string FadeInStateName => fadeInStateName;

        private void Awake()
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
            if (animator == null)
                animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            SceneTransitionManager.RegisterOverlay(this);
        }

        private void OnDisable()
        {
            SceneTransitionManager.UnregisterOverlay(this);
        }

        public void SetInputBlocked(bool blocked)
        {
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = blocked;
                canvasGroup.interactable = blocked;
            }
        }

        public void SnapOpaque()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
        }
    }
}

