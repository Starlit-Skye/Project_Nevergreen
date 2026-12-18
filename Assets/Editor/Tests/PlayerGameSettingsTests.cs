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

        [SetUp]
        public void SetUp()
        {
            _hadPreviousMode = PlayerPrefs.HasKey(PlayerGameSettings.TutorialDisplayModeKey);
            if (_hadPreviousMode)
            {
                _previousModeRaw = PlayerPrefs.GetInt(PlayerGameSettings.TutorialDisplayModeKey);
            }

            PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadPreviousMode)
            {
                PlayerPrefs.SetInt(PlayerGameSettings.TutorialDisplayModeKey, _previousModeRaw);
                PlayerPrefs.Save();
            }
            else
            {
                PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);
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
    }
}

