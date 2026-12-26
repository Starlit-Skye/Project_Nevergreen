using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Nevergreen.Combat;

namespace Nevergreen.Prototype
{
    /// <summary>
    /// Passive world-space HP bar view that follows a CombatCharacter.
    /// Visual updates during combat are driven by CombatPresentationDirector via ICombatHealthBarView.
    /// </summary>
    public class HPBar : MonoBehaviour, ICombatHealthBarView
    {
        [Header("References")]
        public Slider hpSlider;
        [Tooltip("Optional. Assigned to recolor the bar based on health ratio.")]
        public Image fillImage;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI hpText;

        [Header("Status Icons")]
        [Tooltip("The parent container for status effect icons. Should have a HorizontalLayoutGroup or similar layout component.")]
        public RectTransform statusIconContainer;
        [Tooltip("The template prefab used to display a single status effect icon. Should have an Image component in children.")]
        public GameObject statusIconPrefab;

        [Header("Settings")]
        public Vector3 offset = new Vector3(0f, 1.5f, 0f);
        public Color aliveColor = new Color(0.8f, 0.2f, 0.2f); // Red
        public Color pileColor = new Color(0.4f, 0.4f, 0.4f);  // Gray

        private CombatCharacter _target;

        private int _currentMaxHP;
        private Color _currentColor;

        /// <summary>
        /// Bind this view to a target character and snap to its initial live state.
        /// </summary>
        public void Initialize(CombatCharacter target)
        {
            SetTarget(target);
        }

        public void SetTarget(CombatCharacter target)
        {
            _target = target;

            if (nameText != null && target != null)
                nameText.text = target.DisplayName;

            Refresh();
            UpdatePosition();
        }

        private void UpdateStateConfig()
        {
            if (_target == null) return;

            _currentMaxHP = CombatEventRecorder.ResolveDisplayMaxHP(_target);
            _currentColor = _target.IsPile ? pileColor : aliveColor;

            if (fillImage != null)
                fillImage.color = _currentColor;
        }

        public Tween CreateHPTween(int toHP, int maxHP, float duration)
        {
            _currentMaxHP = maxHP;

            float targetRatio = maxHP > 0
                ? (float)toHP / maxHP
                : 0f;

            Tween tween = null;

            if (hpSlider != null)
            {
                tween = hpSlider.DOValue(targetRatio, duration);
            }
            else if (fillImage != null)
            {
                tween = fillImage.DOFillAmount(targetRatio, duration);
            }

            if (tween != null)
            {
                int capturedMax = maxHP;
                int capturedTo = toHP;

                tween.OnUpdate(() =>
                {
                    float currentRatio = hpSlider != null ? hpSlider.value : (fillImage != null ? fillImage.fillAmount : targetRatio);
                    if (hpText != null)
                    {
                        int displayedHP = Mathf.RoundToInt(currentRatio * capturedMax);
                        hpText.text = $"{displayedHP}/{capturedMax}";
                    }
                });

                tween.OnComplete(() =>
                {
                    SetHP(capturedTo, capturedMax);
                });
            }

            return tween;
        }

        public void SetHP(int hp, int maxHP)
        {
            _currentMaxHP = maxHP;

            float ratio = maxHP > 0
                ? (float)hp / maxHP
                : 0f;

            if (hpSlider != null)
            {
                hpSlider.value = ratio;
            }
            else if (fillImage != null)
            {
                fillImage.fillAmount = ratio;
            }

            if (hpText != null)
            {
                hpText.text = maxHP > 0
                    ? $"{hp}/{maxHP}"
                    : "0/0";
            }
        }

        public void SetStatusIcons(IReadOnlyList<StatusIconSnapshot> icons, bool showIcons)
        {
            if (statusIconContainer == null || statusIconPrefab == null) return;

            // Clear existing icons
            for (int i = statusIconContainer.childCount - 1; i >= 0; i--)
            {
                var child = statusIconContainer.GetChild(i);
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }

            if (!showIcons || icons == null || icons.Count == 0) return;

            var config = Data.GameDatabase.Instance != null ? Data.GameDatabase.Instance.CombatConfig : null;
            if (config == null) return;

            for (int i = 0; i < icons.Count; i++)
            {
                var snapshot = icons[i];
                Sprite iconSprite = config.GetStatusIcon(snapshot.StatusType, (Nevergreen.Data.StatTarget)(-1));
                if (iconSprite == null) continue;

                GameObject iconGO = Instantiate(statusIconPrefab, statusIconContainer);
                iconGO.SetActive(true);

                Image img = iconGO.GetComponentInChildren<Image>();
                if (img != null)
                {
                    img.sprite = iconSprite;
                }

                var texts = iconGO.GetComponentsInChildren<TextMeshProUGUI>();
                foreach (var txt in texts)
                {
                    txt.text = snapshot.StackCount > 1 ? snapshot.StackCount.ToString() : "";
                }

                var trigger = iconGO.GetComponent<Nevergreen.UI.StatusIconTooltipTrigger>();
                if (trigger != null)
                {
                    trigger.Initialize(snapshot.Representative);
                }
            }
        }

        /// <summary>
        /// Snaps this HP bar to the target character's current live state.
        /// Used during initialization, turn-start failsafe, Pile/Destroyed finalization, and unit tests.
        /// </summary>
        public void Refresh()
        {
            if (_target == null)
            {
                gameObject.SetActive(false);
                return;
            }

            UpdateStateConfig();
            SetHP(_target.currentHP, _currentMaxHP);

            bool showIcons = _target.IsAlive || _target.IsDowned;
            SetStatusIcons(CombatEventRecorder.BuildStatusIconSnapshots(_target, showIcons), showIcons);

            gameObject.SetActive(_target.IsAlive || _target.IsPile || _target.IsDowned);
        }

        public void UpdatePosition()
        {
            if (_target == null) return;

            transform.position = _target.transform.position + offset;
        }
    }
}
