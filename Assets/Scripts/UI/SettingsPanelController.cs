using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Nevergreen.Audio;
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

        [Header("Audio Settings")]
        [Tooltip("Master volume slider (0.0 to 1.0, representing percentage of PlayerGameSettings.DefaultMasterVolume).")]
        [SerializeField] private Slider masterVolumeSlider;
        [Tooltip("BGM volume slider (0.0 to 1.0, representing percentage of PlayerGameSettings.DefaultBgmVolume).")]
        [SerializeField] private Slider bgmVolumeSlider;
        [Tooltip("SFX volume slider (0.0 to 1.0, representing percentage of PlayerGameSettings.DefaultSfxVolume).")]
        [SerializeField] private Slider sfxVolumeSlider;

        private void OnEnable()
        {
            RefreshTutorialDropdown();
            RefreshVolumeSliders();
        }

        private void RefreshTutorialDropdown()
        {
            if (tutorialTypeDropdown == null) return;

            tutorialTypeDropdown.SetValueWithoutNotify((int)PlayerGameSettings.TutorialDisplayMode);
            tutorialTypeDropdown.RefreshShownValue();
        }

        private void RefreshVolumeSliders()
        {
            RefreshVolumeSlider(masterVolumeSlider, PlayerGameSettings.MasterVolume, PlayerGameSettings.DefaultMasterVolume);
            RefreshVolumeSlider(bgmVolumeSlider, PlayerGameSettings.BgmVolume, PlayerGameSettings.DefaultBgmVolume);
            RefreshVolumeSlider(sfxVolumeSlider, PlayerGameSettings.SfxVolume, PlayerGameSettings.DefaultSfxVolume);
        }

        private static void RefreshVolumeSlider(Slider slider, float currentVolume, float defaultVolume)
        {
            if (slider == null) return;

            slider.SetValueWithoutNotify(VolumeToSlider(currentVolume, defaultVolume));
        }

        /// <summary>
        /// Bound to the Tutorial Type TMP_Dropdown's OnValueChanged(int) event in the Inspector.
        /// Expects optionIndex in TutorialDisplayMode enum order: 0 = None, 1 = Core, 2 = Extra.
        /// </summary>
        public void OnTutorialDisplayModeChanged(int optionIndex)
        {
            PlayerGameSettings.TutorialDisplayMode = (TutorialDisplayMode)optionIndex;
        }

        /// <summary>
        /// Bound to the Master Volume Slider's OnValueChanged(float) event in the Inspector.
        /// </summary>
        public void OnMasterVolumeChanged(float sliderValue)
        {
            PlayerGameSettings.MasterVolume = SliderToVolume(sliderValue, PlayerGameSettings.DefaultMasterVolume);
            ApplyVolumeChange();
        }

        /// <summary>
        /// Bound to the BGM Volume Slider's OnValueChanged(float) event in the Inspector.
        /// </summary>
        public void OnBgmVolumeChanged(float sliderValue)
        {
            PlayerGameSettings.BgmVolume = SliderToVolume(sliderValue, PlayerGameSettings.DefaultBgmVolume);
            ApplyVolumeChange();
        }

        /// <summary>
        /// Bound to the SFX Volume Slider's OnValueChanged(float) event in the Inspector.
        /// </summary>
        public void OnSfxVolumeChanged(float sliderValue)
        {
            PlayerGameSettings.SfxVolume = SliderToVolume(sliderValue, PlayerGameSettings.DefaultSfxVolume);
            ApplyVolumeChange();
        }

        private static void ApplyVolumeChange()
        {
            AudioManager audioManager = AudioManager.Instance;
            if (audioManager != null)
            {
                audioManager.ApplySavedVolumes();
            }
        }

        /// <summary>
        /// Converts a normalized slider value [0, 1] into a linear volume scaled by <paramref name="defaultVolume"/>.
        /// </summary>
        internal static float SliderToVolume(float sliderValue, float defaultVolume)
        {
            if (float.IsNaN(sliderValue) || float.IsNaN(defaultVolume) || defaultVolume <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(Mathf.Clamp01(sliderValue) * defaultVolume);
        }

        /// <summary>
        /// Converts a linear volume into a normalized slider value [0, 1] relative to <paramref name="defaultVolume"/>.
        /// </summary>
        internal static float VolumeToSlider(float volume, float defaultVolume)
        {
            if (float.IsNaN(volume) || float.IsNaN(defaultVolume) || defaultVolume <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(volume / defaultVolume);
        }
    }
}

