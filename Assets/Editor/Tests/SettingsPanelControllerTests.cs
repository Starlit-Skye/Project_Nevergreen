using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Nevergreen.Data;
using Nevergreen.UI;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class SettingsPanelControllerTests
    {
        private bool _hadPreviousMode;
        private int _previousModeRaw;

        private GameObject _panelGo;
        private SettingsPanelController _controller;
        private TMP_Dropdown _dropdown;

        [SetUp]
        public void SetUp()
        {
            _hadPreviousMode = PlayerPrefs.HasKey(PlayerGameSettings.TutorialDisplayModeKey);
            if (_hadPreviousMode)
            {
                _previousModeRaw = PlayerPrefs.GetInt(PlayerGameSettings.TutorialDisplayModeKey);
            }
            PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);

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

            SetPrivateField(_controller, "tutorialTypeDropdown", _dropdown);
        }

        [TearDown]
        public void TearDown()
        {
            if (_panelGo != null && !EditorUtility.IsPersistent(_panelGo))
            {
                Object.DestroyImmediate(_panelGo);
            }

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
    }
}

