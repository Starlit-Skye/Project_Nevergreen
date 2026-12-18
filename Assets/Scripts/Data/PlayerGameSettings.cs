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
    }
}

