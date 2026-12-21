using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Nevergreen.Audio;
using Nevergreen.Data;
using Nevergreen.UI;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class SettingsPanelControllerTests
    {
        private bool _hadPreviousMode;
        private int _previousModeRaw;
        private bool _hadPreviousMasterVolume;
        private float _previousMasterVolume;
        private bool _hadPreviousBgmVolume;
        private float _previousBgmVolume;
        private bool _hadPreviousSfxVolume;
        private float _previousSfxVolume;

        private GameObject _panelGo;
        private SettingsPanelController _controller;
        private TMP_Dropdown _dropdown;
        private Slider _masterSlider;
        private Slider _bgmSlider;
        private Slider _sfxSlider;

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

            _panelGo = new GameObject("SettingsPanel", typeof(RectTransform));
            _controller = _panelGo.AddComponent<SettingsPanelController>();

            var dropdownGo = new GameObject("TutorialTypeDropdown", typeof(RectTransform));
            dropdownGo.transform.SetParent(_panelGo.transform, false);
            _dropdown = dropdownGo.AddComponent<TMP_Dropdown>();
            _dropdown.options = new List<TMP_Dropdown.OptionData>
            {
                new TMP_Dropdown.OptionData("None"),
                new TMP_Dropdown.OptionData("Core"),
                new TMP_Dropdown.OptionData("Extra")
            };

            _masterSlider = CreateSlider("MasterVolumeSlider", _panelGo.transform);
            _bgmSlider = CreateSlider("BgmVolumeSlider", _panelGo.transform);
            _sfxSlider = CreateSlider("SfxVolumeSlider", _panelGo.transform);

            SetPrivateField(_controller, "tutorialTypeDropdown", _dropdown);
            SetPrivateField(_controller, "masterVolumeSlider", _masterSlider);
            SetPrivateField(_controller, "bgmVolumeSlider", _bgmSlider);
            SetPrivateField(_controller, "sfxVolumeSlider", _sfxSlider);
        }

        [TearDown]
        public void TearDown()
        {
            if (_panelGo != null && !EditorUtility.IsPersistent(_panelGo))
            {
                Object.DestroyImmediate(_panelGo);
            }

            CleanupAudioManagerSingleton();

            RestoreIntKey(PlayerGameSettings.TutorialDisplayModeKey, _hadPreviousMode, _previousModeRaw);
            RestoreFloatKey(PlayerGameSettings.MasterVolumeKey, _hadPreviousMasterVolume, _previousMasterVolume);
            RestoreFloatKey(PlayerGameSettings.BgmVolumeKey, _hadPreviousBgmVolume, _previousBgmVolume);
            RestoreFloatKey(PlayerGameSettings.SfxVolumeKey, _hadPreviousSfxVolume, _previousSfxVolume);
            PlayerPrefs.Save();
        }

        private static Slider CreateSlider(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            return slider;
        }

        private static void CleanupAudioManagerSingleton()
        {
            var instanceField = typeof(AudioManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            if (instanceField == null) return;

            var instance = instanceField.GetValue(null) as AudioManager;
            if (instance != null && instance.gameObject != null && !EditorUtility.IsPersistent(instance.gameObject))
            {
                Object.DestroyImmediate(instance.gameObject);
            }
            instanceField.SetValue(null, null);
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

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static void InvokeOnEnable(SettingsPanelController controller)
        {
            var method = typeof(SettingsPanelController).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "OnEnable method not found.");
            method.Invoke(controller, null);
        }

        private static void InvokeOnDisable(SettingsPanelController controller)
        {
            var method = typeof(SettingsPanelController).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "OnDisable method not found.");
            method.Invoke(controller, null);
        }

        [Test]
        public void OnEnable_WithNoSavedSetting_SetsDropdownToExtraWithoutWritingPlayerPrefs()
        {
            _dropdown.SetValueWithoutNotify(0);
            bool callbackFired = false;
            _dropdown.onValueChanged.AddListener(_ => callbackFired = true);

            InvokeOnEnable(_controller);

            Assert.AreEqual((int)TutorialDisplayMode.Extra, _dropdown.value);
            Assert.IsFalse(callbackFired, "Opening the panel must not fire onValueChanged.");
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.TutorialDisplayModeKey), "Opening the panel must not write to PlayerPrefs.");
        }

        [Test]
        public void OnEnable_SyncsDropdownToEachSavedMode()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;
            InvokeOnEnable(_controller);
            Assert.AreEqual((int)TutorialDisplayMode.None, _dropdown.value);

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Core;
            InvokeOnEnable(_controller);
            Assert.AreEqual((int)TutorialDisplayMode.Core, _dropdown.value);

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;
            InvokeOnEnable(_controller);
            Assert.AreEqual((int)TutorialDisplayMode.Extra, _dropdown.value);
        }

        [Test]
        public void OnTutorialDisplayModeChanged_PersistsSelectedMode()
        {
            _controller.OnTutorialDisplayModeChanged((int)TutorialDisplayMode.None);
            Assert.AreEqual(TutorialDisplayMode.None, PlayerGameSettings.TutorialDisplayMode);

            _controller.OnTutorialDisplayModeChanged((int)TutorialDisplayMode.Core);
            Assert.AreEqual(TutorialDisplayMode.Core, PlayerGameSettings.TutorialDisplayMode);

            _controller.OnTutorialDisplayModeChanged((int)TutorialDisplayMode.Extra);
            Assert.AreEqual(TutorialDisplayMode.Extra, PlayerGameSettings.TutorialDisplayMode);
        }

        [Test]
        public void OnEnable_ReSyncsDropdownAfterExternalSettingChange()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Core;
            InvokeOnEnable(_controller);
            Assert.AreEqual((int)TutorialDisplayMode.Core, _dropdown.value);

            // Setting changed externally while panel was closed
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;
            InvokeOnEnable(_controller);
            Assert.AreEqual((int)TutorialDisplayMode.None, _dropdown.value);
        }

        [Test]
        public void OnEnable_WithNullDropdown_DoesNotThrow()
        {
            SetPrivateField(_controller, "tutorialTypeDropdown", null);
            Assert.DoesNotThrow(() => InvokeOnEnable(_controller));
        }

        [Test]
        public void OnEnable_WithNoSavedVolumes_SetsSlidersToFullWithoutNotifyOrWritingPlayerPrefs()
        {
            _masterSlider.SetValueWithoutNotify(0.2f);
            _bgmSlider.SetValueWithoutNotify(0.3f);
            _sfxSlider.SetValueWithoutNotify(0.4f);

            bool callbackFired = false;
            _masterSlider.onValueChanged.AddListener(_ => callbackFired = true);
            _bgmSlider.onValueChanged.AddListener(_ => callbackFired = true);
            _sfxSlider.onValueChanged.AddListener(_ => callbackFired = true);

            InvokeOnEnable(_controller);

            Assert.AreEqual(1f, _masterSlider.value, 0.0001f);
            Assert.AreEqual(1f, _bgmSlider.value, 0.0001f);
            Assert.AreEqual(1f, _sfxSlider.value, 0.0001f);
            Assert.IsFalse(callbackFired, "Opening the panel must not fire slider onValueChanged.");
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.MasterVolumeKey), "Opening the panel must not write MasterVolume.");
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.BgmVolumeKey), "Opening the panel must not write BGMVolume.");
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.SfxVolumeKey), "Opening the panel must not write SFXVolume.");
        }

        [Test]
        public void OnEnable_SyncsVolumeSlidersToSavedSettings()
        {
            PlayerGameSettings.MasterVolume = 0.8f;
            PlayerGameSettings.BgmVolume = 0.5f;
            PlayerGameSettings.SfxVolume = 0.25f;

            InvokeOnEnable(_controller);

            Assert.AreEqual(
                SettingsPanelController.VolumeToSlider(0.8f, PlayerGameSettings.DefaultMasterVolume),
                _masterSlider.value,
                0.0001f);
            Assert.AreEqual(
                SettingsPanelController.VolumeToSlider(0.5f, PlayerGameSettings.DefaultBgmVolume),
                _bgmSlider.value,
                0.0001f);
            Assert.AreEqual(
                SettingsPanelController.VolumeToSlider(0.25f, PlayerGameSettings.DefaultSfxVolume),
                _sfxSlider.value,
                0.0001f);
        }

        [Test]
        public void OnEnable_ReSyncsVolumeSlidersAfterExternalChange()
        {
            PlayerGameSettings.MasterVolume = 0.9f;
            PlayerGameSettings.BgmVolume = 0.6f;
            PlayerGameSettings.SfxVolume = 0.3f;
            InvokeOnEnable(_controller);

            // External change while panel was closed
            PlayerGameSettings.MasterVolume = 0.2f;
            PlayerGameSettings.BgmVolume = 0.7f;
            PlayerGameSettings.SfxVolume = 0.4f;
            InvokeOnEnable(_controller);

            Assert.AreEqual(0.2f, _masterSlider.value, 0.0001f);
            Assert.AreEqual(0.7f, _bgmSlider.value, 0.0001f);
            Assert.AreEqual(0.4f, _sfxSlider.value, 0.0001f);
        }

        [Test]
        public void OnVolumeChanged_PersistsScaledVolumeForAllChannels()
        {
            _controller.OnMasterVolumeChanged(0.8f);
            _controller.OnBgmVolumeChanged(0.5f);
            _controller.OnSfxVolumeChanged(0.25f);

            Assert.AreEqual(
                SettingsPanelController.SliderToVolume(0.8f, PlayerGameSettings.DefaultMasterVolume),
                PlayerGameSettings.MasterVolume,
                0.0001f);
            Assert.AreEqual(
                SettingsPanelController.SliderToVolume(0.5f, PlayerGameSettings.DefaultBgmVolume),
                PlayerGameSettings.BgmVolume,
                0.0001f);
            Assert.AreEqual(
                SettingsPanelController.SliderToVolume(0.25f, PlayerGameSettings.DefaultSfxVolume),
                PlayerGameSettings.SfxVolume,
                0.0001f);
        }

        [Test]
        public void OnEnable_WithNullVolumeSliders_DoesNotThrow()
        {
            SetPrivateField(_controller, "masterVolumeSlider", null);
            SetPrivateField(_controller, "bgmVolumeSlider", null);
            SetPrivateField(_controller, "sfxVolumeSlider", null);

            Assert.DoesNotThrow(() => InvokeOnEnable(_controller));
        }

        [Test]
        public void SliderToVolume_ScalesRelativeToDefault()
        {
            Assert.AreEqual(0.8f, SettingsPanelController.SliderToVolume(0.8f, 1f), 0.0001f);
            Assert.AreEqual(0.56f, SettingsPanelController.SliderToVolume(0.8f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.SliderToVolume(0f, 0.7f), 0.0001f);
            Assert.AreEqual(0.7f, SettingsPanelController.SliderToVolume(1f, 0.7f), 0.0001f);
            Assert.AreEqual(0.7f, SettingsPanelController.SliderToVolume(1.5f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.SliderToVolume(-0.2f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.SliderToVolume(0.8f, 0f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.SliderToVolume(float.NaN, 0.7f), 0.0001f);
        }

        [Test]
        public void VolumeToSlider_NormalizesRelativeToDefaultAndClamps()
        {
            Assert.AreEqual(0.8f, SettingsPanelController.VolumeToSlider(0.8f, 1f), 0.0001f);
            Assert.AreEqual(0.8f, SettingsPanelController.VolumeToSlider(0.56f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.VolumeToSlider(0f, 0.7f), 0.0001f);
            Assert.AreEqual(1f, SettingsPanelController.VolumeToSlider(0.7f, 0.7f), 0.0001f);
            // Saved volume above default clamps slider to 100%
            Assert.AreEqual(1f, SettingsPanelController.VolumeToSlider(1f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.VolumeToSlider(-0.5f, 0.7f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.VolumeToSlider(0.5f, 0f), 0.0001f);
            Assert.AreEqual(0f, SettingsPanelController.VolumeToSlider(float.NaN, 0.7f), 0.0001f);
        }

        [Test]
        public void SliderValueChanged_AfterOnEnable_UpdatesPlayerGameSettingsToZero()
        {
            InvokeOnEnable(_controller);

            _masterSlider.value = 0f;
            _bgmSlider.value = 0f;
            _sfxSlider.value = 0f;

            Assert.AreEqual(0f, PlayerGameSettings.MasterVolume, 0.0001f);
            Assert.AreEqual(0f, PlayerGameSettings.BgmVolume, 0.0001f);
            Assert.AreEqual(0f, PlayerGameSettings.SfxVolume, 0.0001f);
        }

        [Test]
        public void OnDisable_UnsubscribesVolumeSliders()
        {
            InvokeOnEnable(_controller);
            InvokeOnDisable(_controller);

            _masterSlider.value = 0.2f;
            _bgmSlider.value = 0.3f;
            _sfxSlider.value = 0.4f;

            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.MasterVolumeKey));
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.BgmVolumeKey));
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerGameSettings.SfxVolumeKey));
        }
    }
}

