using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nevergreen.Data;
using Nevergreen.UI;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class TheatreUIControllerTests
    {
        private GameObject _controllerGo;
        private TheatreUIController _controller;
        private GameObject _buttonGo;
        private GameObject _textGo;
        private TextMeshProUGUI _textMesh;

        [SetUp]
        public void Setup()
        {
            RunSessionManager.Clear();

            _controllerGo = new GameObject("TheatreUIController");
            _controller = _controllerGo.AddComponent<TheatreUIController>();
            _controller.baseUnlockCost = 75;
            _controller.costIncreasePerUnlock = 25;

            _buttonGo = new GameObject("FixProjectorButton");
            _buttonGo.AddComponent<Button>();
            _textGo = new GameObject("ButtonText");
            _textGo.transform.SetParent(_buttonGo.transform);
            _textMesh = _textGo.AddComponent<TextMeshProUGUI>();

            _controller.fixProjectorButton = _buttonGo;
            
            _controller.skillSelectionPanel = new GameObject("SkillSelectionPanel");
            _controller.skillSelectionPanel.SetActive(false);
            _controller.skillsContainer = new GameObject("SkillsContainer").transform;
            _controller.confirmButton = new GameObject("ConfirmButton").AddComponent<Button>();
            _controller.leaveButton = new GameObject("LeaveButton").AddComponent<Button>();
            
            _controller.marionetteButtons = new Button[4];
            _controller.marionetteButtonTexts = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                var mbGo = new GameObject($"MB{i}");
                _controller.marionetteButtons[i] = mbGo.AddComponent<Button>();
                var mbtGo = new GameObject($"MBT{i}");
                mbtGo.transform.SetParent(mbGo.transform);
                _controller.marionetteButtonTexts[i] = mbtGo.AddComponent<TextMeshProUGUI>();
            }

            var skillItemPrefabGo = new GameObject("SkillItemPrefab");
            skillItemPrefabGo.AddComponent<Button>();
            skillItemPrefabGo.AddComponent<Image>();
            skillItemPrefabGo.AddComponent<SkillTooltipTrigger>();
            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(skillItemPrefabGo.transform);
            labelGo.AddComponent<TextMeshProUGUI>();
            _controller.skillListItemPrefab = skillItemPrefabGo;

            // Invoke OnEnable via reflection to ensure listeners are hooked up and _currentCost is initialized
            InvokeLifecycle("OnEnable");
        }

        private void InvokeLifecycle(string methodName)
        {
            var method = typeof(TheatreUIController).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            method?.Invoke(_controller, null);
        }

        private PartyMemberInfo AddMemberWithLockedSkills(params string[] skillIds)
        {
            var character = ScriptableObject.CreateInstance<CharacterData>();
            character.displayName = "TestMarionette";
            character.totalSkillPool = new List<SkillData>();
            foreach (var id in skillIds)
            {
                var skill = ScriptableObject.CreateInstance<SkillData>();
                skill.skillId = id;
                skill.displayName = id;
                character.totalSkillPool.Add(skill);
            }

            var member = new PartyMemberInfo { character = character };
            RunSessionManager.CurrentParty.Add(member);
            return member;
        }

        [TearDown]
        public void TearDown()
        {
            RunSessionManager.Clear();

            if (_controllerGo != null)
                Object.DestroyImmediate(_controllerGo);
            if (_buttonGo != null)
                Object.DestroyImmediate(_buttonGo);
        }

        [Test]
        public void OnEnable_SetsButtonTextUsingBaseUnlockCost()
        {
            _controller.UpdateDisplay();
            Assert.AreEqual("Spend 75 Scraps, unlock a Marionette's skill.", _textMesh.text);
        }

        [Test]
        public void UpdateDisplay_WithExplicitCost_SetsButtonText()
        {
            _controller.UpdateDisplay(120);
            Assert.AreEqual("Spend 120 Scraps, unlock a Marionette's skill.", _textMesh.text);
        }

        [Test]
        public void UpdateDisplay_NullButton_DoesNotThrow()
        {
            _controller.fixProjectorButton = null;
            Assert.DoesNotThrow(() => _controller.UpdateDisplay());
        }

        [Test]
        public void UpdateDisplay_EnoughScrapsAndLockedSkill_ButtonIsInteractable()
        {
            RunSessionManager.GrantScraps(100);
            AddMemberWithLockedSkills("skill_1");
            _controller.UpdateDisplay(75);
            Assert.IsTrue(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void UpdateDisplay_NotEnoughScraps_ButtonIsNotInteractable()
        {
            RunSessionManager.GrantScraps(50);
            AddMemberWithLockedSkills("skill_1");
            _controller.UpdateDisplay(75);
            Assert.IsFalse(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void UpdateDisplay_NoLockedSkillsRemaining_ButtonIsNotInteractable()
        {
            RunSessionManager.GrantScraps(500);
            var member = AddMemberWithLockedSkills("skill_1");
            member.unlockedSkills.Add(member.character.totalSkillPool[0]);

            _controller.UpdateDisplay(75);
            Assert.IsFalse(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void OnRepairButtonClicked_SpendsScraps()
        {
            RunSessionManager.GrantScraps(100);
            AddMemberWithLockedSkills("skill_1");
            
            _controller.OnRepairButtonClicked();

            Assert.AreEqual(25, RunSessionManager.Scraps);
        }

        [Test]
        public void ButtonClick_InvokesRepairAndSpendsScraps()
        {
            RunSessionManager.GrantScraps(100);
            AddMemberWithLockedSkills("skill_1");

            // Update display so the button becomes interactable
            _controller.UpdateDisplay();

            // Invoke the button's onClick event
            var button = _buttonGo.GetComponent<Button>();
            Assert.IsTrue(button.interactable);
            button.onClick.Invoke();

            Assert.AreEqual(25, RunSessionManager.Scraps);
            Assert.IsFalse(button.interactable); // Disabled while skillSelectionPanel is open
        }

        [Test]
        public void PartyMemberInfo_UnlockedSkills_DefaultIsEmpty()
        {
            var info = new PartyMemberInfo();
            Assert.IsNotNull(info.unlockedSkills);
            Assert.AreEqual(0, info.unlockedSkills.Count);
        }

        [Test]
        public void OnRepairButtonClicked_ShowsSkillSelectionPanelAndPopulatesMarionettes()
        {
            RunSessionManager.GrantScraps(100);

            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.skillId = "skill_1";

            var character1 = ScriptableObject.CreateInstance<CharacterData>();
            character1.displayName = "TestMarionette1";
            character1.totalSkillPool = new List<SkillData> { skill };
            var character2 = ScriptableObject.CreateInstance<CharacterData>();
            character2.displayName = "TestMarionette2";

            RunSessionManager.CurrentParty.Add(new PartyMemberInfo { character = character1 });
            RunSessionManager.CurrentParty.Add(new PartyMemberInfo { character = character2 });

            _controller.skillSelectionPanel.SetActive(false);

            _controller.OnRepairButtonClicked();

            Assert.IsTrue(_controller.skillSelectionPanel.activeSelf);
            Assert.AreEqual("TestMarionette1", _controller.marionetteButtonTexts[0].text);
            Assert.IsTrue(_controller.marionetteButtons[0].interactable);
            Assert.AreEqual("TestMarionette2", _controller.marionetteButtonTexts[1].text);
            Assert.IsTrue(_controller.marionetteButtons[1].interactable);
            
            // Unused slots
            Assert.AreEqual("", _controller.marionetteButtonTexts[2].text);
            Assert.IsFalse(_controller.marionetteButtons[2].interactable);
            Assert.AreEqual("", _controller.marionetteButtonTexts[3].text);
            Assert.IsFalse(_controller.marionetteButtons[3].interactable);

            // Confirm button should be disabled initially
            Assert.IsFalse(_controller.confirmButton.interactable);
        }

        [Test]
        public void OnMarionetteSelected_PopulatesSkills()
        {
            RunSessionManager.Clear();
            RunSessionManager.GrantScraps(100);

            var skill1 = ScriptableObject.CreateInstance<SkillData>();
            skill1.skillId = "skill_1";
            skill1.displayName = "Skill 1";
            
            var skill2 = ScriptableObject.CreateInstance<SkillData>();
            skill2.skillId = "skill_2";
            skill2.displayName = "Skill 2";

            var character = ScriptableObject.CreateInstance<CharacterData>();
            character.totalSkillPool = new List<SkillData> { skill1, skill2 };
            var member = new PartyMemberInfo { character = character };
            
            // Add a skill to unlockedSkills
            member.unlockedSkills.Add(skill1);

            RunSessionManager.CurrentParty.Add(member);

            _controller.OnRepairButtonClicked(); // Setup

            // Simulate clicking first marionette
            _controller.marionetteButtons[0].onClick.Invoke();

            // Verify skills populated
            Assert.AreEqual(2, _controller.skillsContainer.childCount);
            
            var item1 = _controller.skillsContainer.GetChild(0).gameObject;
            var item2 = _controller.skillsContainer.GetChild(1).gameObject;

            Assert.AreEqual("Skill 1", item1.GetComponentInChildren<TextMeshProUGUI>().text);
            Assert.AreEqual("Skill 2", item2.GetComponentInChildren<TextMeshProUGUI>().text);

            // Skill 1 is already unlocked, should be non-interactable
            Assert.IsFalse(item1.GetComponent<Button>().interactable);
            // Skill 2 is not unlocked, should be interactable
            Assert.IsTrue(item2.GetComponent<Button>().interactable);
        }

        [Test]
        public void OnSkillClicked_EnablesConfirmButton()
        {
            RunSessionManager.Clear();
            RunSessionManager.GrantScraps(100);

            var skill1 = ScriptableObject.CreateInstance<SkillData>();
            skill1.skillId = "skill_1";
            var character = ScriptableObject.CreateInstance<CharacterData>();
            character.totalSkillPool = new List<SkillData> { skill1 };
            RunSessionManager.CurrentParty.Add(new PartyMemberInfo { character = character });

            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();

            var item1 = _controller.skillsContainer.GetChild(0).gameObject;
            
            Assert.IsFalse(_controller.confirmButton.interactable);
            
            item1.GetComponent<Button>().onClick.Invoke();
            
            Assert.IsTrue(_controller.confirmButton.interactable);
        }

        [Test]
        public void OnConfirmClicked_UnlocksSkillIncreasesCostAndKeepsRoomOpen()
        {
            RunSessionManager.GrantScraps(300);
            var member = AddMemberWithLockedSkills("skill_1", "skill_2", "skill_3");
            var skill1 = member.character.totalSkillPool[0];
            var skill2 = member.character.totalSkillPool[1];

            // First unlock (costs 75)
            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(0).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.IsTrue(member.unlockedSkills.Contains(skill1));
            Assert.IsFalse(member.equippedSkills.Contains(skill1));
            Assert.IsFalse(_controller.skillSelectionPanel.activeSelf);
            Assert.IsTrue(_controller.gameObject.activeSelf);
            Assert.IsFalse(RunSessionManager.RoomCompleted);
            Assert.AreEqual(225, RunSessionManager.Scraps);
            Assert.AreEqual("Spend 100 Scraps, unlock a Marionette's skill.", _textMesh.text);
            Assert.IsTrue(_buttonGo.GetComponent<Button>().interactable);

            // Second unlock (costs 100)
            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(1).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.IsTrue(member.unlockedSkills.Contains(skill2));
            Assert.AreEqual(125, RunSessionManager.Scraps);
            Assert.AreEqual("Spend 125 Scraps, unlock a Marionette's skill.", _textMesh.text);
            Assert.IsTrue(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void OnConfirmClicked_DisablesButtonWhenScrapsInsufficientForNextCost()
        {
            RunSessionManager.GrantScraps(150);
            AddMemberWithLockedSkills("skill_1", "skill_2");

            // First unlock costs 75 -> 75 scraps left, next unlock costs 100
            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(0).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.AreEqual(75, RunSessionManager.Scraps);
            Assert.AreEqual("Spend 100 Scraps, unlock a Marionette's skill.", _textMesh.text);
            Assert.IsFalse(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void OnConfirmClicked_DisablesButtonWhenAllSkillsUnlocked()
        {
            RunSessionManager.GrantScraps(500);
            AddMemberWithLockedSkills("skill_1");

            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(0).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.IsFalse(_buttonGo.GetComponent<Button>().interactable);
        }

        [Test]
        public void ReEnablingController_ResetsCostToBase()
        {
            RunSessionManager.GrantScraps(300);
            AddMemberWithLockedSkills("skill_1", "skill_2");

            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(0).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.AreEqual("Spend 100 Scraps, unlock a Marionette's skill.", _textMesh.text);

            // Simulate leaving and entering a new Theatre room
            InvokeLifecycle("OnDisable");
            InvokeLifecycle("OnEnable");

            Assert.AreEqual("Spend 75 Scraps, unlock a Marionette's skill.", _textMesh.text);
        }

        [Test]
        public void LeaveButton_CompletesRoomAfterUnlockingSkills()
        {
            RunSessionManager.GrantScraps(200);
            var member = AddMemberWithLockedSkills("skill_1", "skill_2");

            _controller.OnRepairButtonClicked();
            _controller.marionetteButtons[0].onClick.Invoke();
            _controller.skillsContainer.GetChild(0).GetComponent<Button>().onClick.Invoke();
            _controller.confirmButton.onClick.Invoke();

            Assert.IsFalse(RunSessionManager.RoomCompleted);

            _controller.leaveButton.onClick.Invoke();

            Assert.IsTrue(RunSessionManager.RoomCompleted);
            Assert.IsFalse(_controller.gameObject.activeSelf);
            Assert.AreEqual(1, member.unlockedSkills.Count);
        }
    }
}
