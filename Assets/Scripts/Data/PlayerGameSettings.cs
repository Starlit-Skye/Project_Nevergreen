using System;
using UnityEngine;

namespace Nevergreen.Data
{
    /// <summary>
    /// Player preference controlling which tutorial popups are displayed.
    /// </summary>
    public enum TutorialDisplayMode
    {
        None,
        Core,
        Extra
    }

    /// <summary>
    /// Centralized accessor for PlayerPrefs-backed player settings.
    /// </summary>
    public static class PlayerGameSettings
    {
        // --- Tutorial Settings ---

        public const string TutorialDisplayModeKey = "TutorialDisplayMode";
        public const TutorialDisplayMode DefaultTutorialDisplayMode = TutorialDisplayMode.Extra;

        /// <summary>
        /// Gets or sets which tutorial popups are allowed to display (persisted in PlayerPrefs).
        /// Defaults to <see cref="TutorialDisplayMode.Extra"/> if unset or invalid.
        /// </summary>
        public static TutorialDisplayMode TutorialDisplayMode
        {
            get
            {
                int raw = PlayerPrefs.GetInt(TutorialDisplayModeKey, (int)DefaultTutorialDisplayMode);
                return Enum.IsDefined(typeof(TutorialDisplayMode), raw)
                    ? (TutorialDisplayMode)raw
                    : DefaultTutorialDisplayMode;
            }
            set
            {
                PlayerPrefs.SetInt(TutorialDisplayModeKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Returns true if a tutorial popup of the given <see cref="TutorialType"/>
        /// should be displayed under the current <see cref="TutorialDisplayMode"/> setting.
        /// </summary>
        public static bool ShouldDisplayTutorial(TutorialType type)
        {
            switch (TutorialDisplayMode)
            {
                case TutorialDisplayMode.None:
                    return false;
                case TutorialDisplayMode.Core:
                    return type == TutorialType.Core;
                case TutorialDisplayMode.Extra:
                default:
                    return true;
            }
        }

        // --- Audio Settings ---

        public const string MasterVolumeKey = "MasterVolume";
        public const string BgmVolumeKey = "BGMVolume";
        public const string SfxVolumeKey = "SFXVolume";

        public const float DefaultMasterVolume = 1f;
        public const float DefaultBgmVolume = 1f;
        public const float DefaultSfxVolume = 1f;

        /// <summary>
        /// Gets or sets the master volume (0.0 to 1.0, persisted in PlayerPrefs).
        /// Defaults to <see cref="DefaultMasterVolume"/> if unset and clamps values to [0, 1].
        /// </summary>
        public static float MasterVolume
        {
            get => GetVolume(MasterVolumeKey, DefaultMasterVolume);
            set => SetVolume(MasterVolumeKey, value, DefaultMasterVolume);
        }

        /// <summary>
        /// Gets or sets the BGM volume (0.0 to 1.0, persisted in PlayerPrefs).
        /// Defaults to <see cref="DefaultBgmVolume"/> if unset and clamps values to [0, 1].
        /// </summary>
        public static float BgmVolume
        {
            get => GetVolume(BgmVolumeKey, DefaultBgmVolume);
            set => SetVolume(BgmVolumeKey, value, DefaultBgmVolume);
        }

        /// <summary>
        /// Gets or sets the SFX volume (0.0 to 1.0, persisted in PlayerPrefs).
        /// Defaults to <see cref="DefaultSfxVolume"/> if unset and clamps values to [0, 1].
        /// </summary>
        public static float SfxVolume
        {
            get => GetVolume(SfxVolumeKey, DefaultSfxVolume);
            set => SetVolume(SfxVolumeKey, value, DefaultSfxVolume);
        }

        private static float GetVolume(string key, float defaultValue)
        {
            float raw = PlayerPrefs.GetFloat(key, defaultValue);
            return float.IsNaN(raw) ? defaultValue : Mathf.Clamp01(raw);
        }

        private static void SetVolume(string key, float value, float defaultValue)
        {
            float clamped = float.IsNaN(value) ? defaultValue : Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(key, clamped);
            PlayerPrefs.Save();
        }
    }
}

