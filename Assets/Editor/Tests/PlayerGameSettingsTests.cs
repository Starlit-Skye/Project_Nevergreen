using NUnit.Framework;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class PlayerGameSettingsTests
    {
        private bool _hadPreviousMode;
        private int _previousModeRaw;
        private bool _hadPreviousMasterVolume;
        private float _previousMasterVolume;
        private bool _hadPreviousBgmVolume;
        private float _previousBgmVolume;
        private bool _hadPreviousSfxVolume;
        private float _previousSfxVolume;

        [SetUp]
        public void SetUp()
        {
            _hadPreviousMode = PlayerPrefs.HasKey(PlayerGameSettings.TutorialDisplayModeKey);
            if (_hadPreviousMode)
            {
                _previousModeRaw = PlayerPrefs.GetInt(PlayerGameSettings.TutorialDisplayModeKey);
            }

            _hadPreviousMasterVolume = PlayerPrefs.HasKey(PlayerGameSettings.MasterVolumeKey);
            if (_hadPreviousMasterVolume)
            {
                _previousMasterVolume = PlayerPrefs.GetFloat(PlayerGameSettings.MasterVolumeKey);
            }

            _hadPreviousBgmVolume = PlayerPrefs.HasKey(PlayerGameSettings.BgmVolumeKey);
            if (_hadPreviousBgmVolume)
            {
                _previousBgmVolume = PlayerPrefs.GetFloat(PlayerGameSettings.BgmVolumeKey);
            }

            _hadPreviousSfxVolume = PlayerPrefs.HasKey(PlayerGameSettings.SfxVolumeKey);
            if (_hadPreviousSfxVolume)
            {
                _previousSfxVolume = PlayerPrefs.GetFloat(PlayerGameSettings.SfxVolumeKey);
            }

            PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);
            PlayerPrefs.DeleteKey(PlayerGameSettings.MasterVolumeKey);
            PlayerPrefs.DeleteKey(PlayerGameSettings.BgmVolumeKey);
            PlayerPrefs.DeleteKey(PlayerGameSettings.SfxVolumeKey);
        }

        [TearDown]
        public void TearDown()
        {
            RestoreIntKey(PlayerGameSettings.TutorialDisplayModeKey, _hadPreviousMode, _previousModeRaw);
            RestoreFloatKey(PlayerGameSettings.MasterVolumeKey, _hadPreviousMasterVolume, _previousMasterVolume);
            RestoreFloatKey(PlayerGameSettings.BgmVolumeKey, _hadPreviousBgmVolume, _previousBgmVolume);
            RestoreFloatKey(PlayerGameSettings.SfxVolumeKey, _hadPreviousSfxVolume, _previousSfxVolume);
            PlayerPrefs.Save();
        }

        private static void RestoreIntKey(string key, bool hadPrevious, int previousValue)
        {
            if (hadPrevious)
            {
                PlayerPrefs.SetInt(key, previousValue);
            }
            else
            {
                PlayerPrefs.DeleteKey(key);
            }
        }

        private static void RestoreFloatKey(string key, bool hadPrevious, float previousValue)
        {
            if (hadPrevious)
            {
                PlayerPrefs.SetFloat(key, previousValue);
            }
            else
            {
                PlayerPrefs.DeleteKey(key);
            }
        }

        [Test]
        public void TutorialDisplayMode_DefaultsToExtra_WhenUnset()
        {
            Assert.AreEqual(TutorialDisplayMode.Extra, PlayerGameSettings.TutorialDisplayMode);
        }

        [Test]
        public void TutorialDisplayMode_SetAndGet_RoundTripsAllValues()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;
            Assert.AreEqual(TutorialDisplayMode.None, PlayerGameSettings.TutorialDisplayMode);

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Core;
            Assert.AreEqual(TutorialDisplayMode.Core, PlayerGameSettings.TutorialDisplayMode);

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;
            Assert.AreEqual(TutorialDisplayMode.Extra, PlayerGameSettings.TutorialDisplayMode);
        }

        [Test]
        public void TutorialDisplayMode_InvalidStoredValue_FallsBackToExtra()
        {
            PlayerPrefs.SetInt(PlayerGameSettings.TutorialDisplayModeKey, 999);
            Assert.AreEqual(TutorialDisplayMode.Extra, PlayerGameSettings.TutorialDisplayMode);

            PlayerPrefs.SetInt(PlayerGameSettings.TutorialDisplayModeKey, -1);
            Assert.AreEqual(TutorialDisplayMode.Extra, PlayerGameSettings.TutorialDisplayMode);
        }

        [Test]
        public void ShouldDisplayTutorial_MatchesTruthTableForAllModesAndTypes()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;
            Assert.IsFalse(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Core));
            Assert.IsFalse(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Extra));

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Core;
            Assert.IsTrue(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Core));
            Assert.IsFalse(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Extra));

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;
            Assert.IsTrue(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Core));
            Assert.IsTrue(PlayerGameSettings.ShouldDisplayTutorial(TutorialType.Extra));
        }

        [Test]
        public void AudioVolumes_DefaultToOne_WhenUnset()
        {
            Assert.AreEqual(1f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(1f, PlayerGameSettings.BgmVolume, 0.0001f);
            Assert.AreEqual(1f, PlayerGameSettings.SfxVolume, 0.0001f);
        }

        [Test]
        public void AudioVolumes_SetAndGet_RoundTripsAllChannels()
        {
            PlayerGameSettings.MasterVolume = 0.25f;
            PlayerGameSettings.BgmVolume = 0.5f;
            PlayerGameSettings.SfxVolume = 0.75f;

            Assert.AreEqual(0.25f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(0.5f, PlayerGameSettings.BgmVolume, 0.0001f);
            Assert.AreEqual(0.75f, PlayerGameSettings.SfxVolume, 0.0001f);

            Assert.AreEqual(0.25f, PlayerPrefs.GetFloat(PlayerGameSettings.MasterVolumeKey), 0.0001f);
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat(PlayerGameSettings.BgmVolumeKey), 0.0001f);
            Assert.AreEqual(0.75f, PlayerPrefs.GetFloat(PlayerGameSettings.SfxVolumeKey), 0.0001f);

            PlayerGameSettings.MasterVolume = 0f;
            PlayerGameSettings.BgmVolume = 1f;
            Assert.AreEqual(0f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(1f, PlayerGameSettings.BgmVolume, 0.0001f);
        }

        [Test]
        public void AudioVolumes_OutOfRangeAssignedValues_AreClampedToZeroOne()
        {
            PlayerGameSettings.MasterVolume = -0.5f;
            PlayerGameSettings.BgmVolume = 2.5f;
            PlayerGameSettings.SfxVolume = float.NaN;

            Assert.AreEqual(0f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(1f, PlayerGameSettings.BgmVolume, 0.0001f);
            Assert.AreEqual(PlayerGameSettings.DefaultSfxVolume, PlayerGameSettings.SfxVolume, 0.0001f);

            Assert.AreEqual(0f, PlayerPrefs.GetFloat(PlayerGameSettings.MasterVolumeKey), 0.0001f);
            Assert.AreEqual(1f, PlayerPrefs.GetFloat(PlayerGameSettings.BgmVolumeKey), 0.0001f);
            Assert.AreEqual(PlayerGameSettings.DefaultSfxVolume, PlayerPrefs.GetFloat(PlayerGameSettings.SfxVolumeKey), 0.0001f);
        }

        [Test]
        public void AudioVolumes_CorruptStoredValues_AreClampedOrFallbackOnRead()
        {
            PlayerPrefs.SetFloat(PlayerGameSettings.MasterVolumeKey, -3f);
            PlayerPrefs.SetFloat(PlayerGameSettings.BgmVolumeKey, 4.2f);
            PlayerPrefs.SetFloat(PlayerGameSettings.SfxVolumeKey, float.NaN);

            Assert.AreEqual(0f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(1f, PlayerGameSettings.BgmVolume, 0.0001f);
            Assert.AreEqual(PlayerGameSettings.DefaultSfxVolume, PlayerGameSettings.SfxVolume, 0.0001f);
        }

        [Test]
        public void AudioVolumeKeys_RemainBackwardsCompatible()
        {
            Assert.AreEqual("MasterVolume", PlayerGameSettings.MasterVolumeKey);
            Assert.AreEqual("BGMVolume", PlayerGameSettings.BgmVolumeKey);
            Assert.AreEqual("SFXVolume", PlayerGameSettings.SfxVolumeKey);
        }

        [Test]
        public void AudioConfig_VolumeProperties_ReadThroughFromPlayerGameSettings()
        {
            AudioConfig config = ScriptableObject.CreateInstance<AudioConfig>();
            try
            {
                Assert.AreEqual(1f, config.MasterVolume, 0.0001f);
                Assert.AreEqual(1f, config.BgmVolume, 0.0001f);
                Assert.AreEqual(1f, config.SfxVolume, 0.0001f);

                PlayerGameSettings.MasterVolume = 0.6f;
                PlayerGameSettings.BgmVolume = 0.4f;
                PlayerGameSettings.SfxVolume = 0.8f;

                Assert.AreEqual(0.6f, config.MasterVolume, 0.0001f);
                Assert.AreEqual(0.4f, config.BgmVolume, 0.0001f);
                Assert.AreEqual(0.8f, config.SfxVolume, 0.0001f);
            }
            finally
            {
                if (config != null && !UnityEditor.EditorUtility.IsPersistent(config))
                {
                    Object.DestroyImmediate(config);
                }
            }
        }
    }
}

