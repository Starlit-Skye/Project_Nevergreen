using TMPro;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.UI
{
    /// <summary>
    /// Controller for the Settings panel.
    /// Syncs UI controls with persisted <see cref="PlayerGameSettings"/> values when opened.
    /// </summary>
    public class SettingsPanelController : MonoBehaviour
    {
        [Header("Tutorial Settings")]
        [Tooltip("Dropdown for TutorialDisplayMode. Options must match enum order: 0 = None, 1 = Core, 2 = Extra.")]
        [SerializeField] private TMP_Dropdown tutorialTypeDropdown;

        private void OnEnable()
        {
            RefreshTutorialDropdown();
        }

        private void RefreshTutorialDropdown()
        {
            if (tutorialTypeDropdown == null) return;

            tutorialTypeDropdown.SetValueWithoutNotify((int)PlayerGameSettings.TutorialDisplayMode);
            tutorialTypeDropdown.RefreshShownValue();
        }

        /// <summary>
        /// Bound to the Tutorial Type TMP_Dropdown's OnValueChanged(int) event in the Inspector.
        /// Expects optionIndex in TutorialDisplayMode enum order: 0 = None, 1 = Core, 2 = Extra.
        /// </summary>
        public void OnTutorialDisplayModeChanged(int optionIndex)
        {
            PlayerGameSettings.TutorialDisplayMode = (TutorialDisplayMode)optionIndex;
        }
    }
}

