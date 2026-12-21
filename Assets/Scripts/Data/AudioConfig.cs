using UnityEngine;
using UnityEngine.Audio;

namespace Nevergreen.Data
{
    [CreateAssetMenu(fileName = "NewAudioConfig", menuName = "Nevergreen/Data/Audio Config")]
    public class AudioConfig : ScriptableObject
    {
        [Header("Mixer")]
        public AudioMixer mainMixer;

        /// <summary>
        /// Current master volume (0.0 to 1.0), read from <see cref="PlayerGameSettings"/>.
        /// </summary>
        public float MasterVolume => PlayerGameSettings.MasterVolume;

        /// <summary>
        /// Current BGM volume (0.0 to 1.0), read from <see cref="PlayerGameSettings"/>.
        /// </summary>
        public float BgmVolume => PlayerGameSettings.BgmVolume;

        /// <summary>
        /// Current SFX volume (0.0 to 1.0), read from <see cref="PlayerGameSettings"/>.
        /// </summary>
        public float SfxVolume => PlayerGameSettings.SfxVolume;

        [Header("Default Music")]
        public AudioClip defaultMainMenuMusic;
        public AudioClip defaultExplorationMusic;
        public AudioClip defaultBattleMusic;
        public AudioClip victoryJingle;
    }
}
