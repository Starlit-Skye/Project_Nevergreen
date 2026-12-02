using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nevergreen.Data;
using Nevergreen.UI;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class MarionetteSelectionControllerTests
    {
        private GameObject _controllerGo;
        private MarionetteSelectionController _controller;
        
        private MarionetteDatabase _marionetteDb;
        private TraitDatabase _traitDb;
        private GlobalConfig _globalConfig;
        private GameDatabase _gameDatabase;

        private CharacterData _charCecilia;
        private CharacterData _charOther;

        private List<GameObject> _createdObjects;
        private List<ScriptableObject> _createdAssets;

        [SetUp]
        public void Setup()
        {
            RunSessionManager.Clear();
            _createdObjects = new List<GameObject>();
            _createdAssets = new List<ScriptableObject>();

            // Create databases & config
            _marionetteDb = ScriptableObject.CreateInstance<MarionetteDatabase>();
            _marionetteDb.marionettes = new List<CharacterData>();

            _traitDb = ScriptableObject.CreateInstance<TraitDatabase>();
            _traitDb.perfections = new List<TraitData>();
            _traitDb.imperfections = new List<TraitData>();

            _globalConfig = ScriptableObject.CreateInstance<GlobalConfig>();
            _globalConfig.marionetteChoiceCount = 2;
            _globalConfig.maxPerfections = 1;
            _globalConfig.maxImperfections = 1;

            // Stats
            var stats = CombatTestHelper.CreateStatBlock();

            // Create character templates
            _charCecilia = CombatTestHelper.CreateCharacterData("ceci", "Cecilia", stats, CharacterTeamType.Player);
            _charCecilia.availableSkills = new List<SkillData>();
            _charCecilia.totalSkillPool = new List<SkillData>();
            _marionetteDb.marionettes.Add(_charCecilia);

            _charOther = CombatTestHelper.CreateCharacterData("other", "Other Hero", stats, CharacterTeamType.Player);
            _charOther.availableSkills = new List<SkillData>();
            _charOther.totalSkillPool = new List<SkillData>();
            _marionetteDb.marionettes.Add(_charOther);

            // Create GameObject & Controller
            // Inject mock GameDatabase
            _gameDatabase = GameDatabase.CreateForTesting(
                globalCfg: _globalConfig,
                marionettes: _marionetteDb,
                traits: _traitDb
            );
            GameDatabase.SetInstanceForTesting(_gameDatabase);

            _controllerGo = new GameObject("MarionetteSelectionController");
            _createdObjects.Add(_controllerGo);
            _controller = _controllerGo.AddComponent<MarionetteSelectionController>();

            _controller.combatSceneName = ""; // Avoid actually loading scenes in EditMode tests

            // Setup mock UI elements
            var containerGo = new GameObject("ChoicesContainer");
            _createdObjects.Add(containerGo);

            var choiceGo = new GameObject("ChoiceButtonTemplate");
            _createdObjects.Add(choiceGo);
            choiceGo.transform.SetParent(containerGo.transform);
            var choiceBtn = choiceGo.AddComponent<Button>();
            var choiceImage = choiceGo.AddComponent<Image>();
            var choiceTxtGo = new GameObject("ChoiceText");
            _createdObjects.Add(choiceTxtGo);
            choiceTxtGo.transform.SetParent(choiceGo.transform);
            var choiceTxt = choiceTxtGo.AddComponent<TextMeshProUGUI>();

            _controller.choiceButtons = new Button[] { choiceBtn };
            _controller.choiceTexts = new TextMeshProUGUI[] { choiceTxt };

            // Setup Party Buttons
            _controller.partyMemberButtons = new Button[4];
            _controller.partyMemberTexts = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                var partyGo = new GameObject($"PartyMemberButton_{i}");
                _createdObjects.Add(partyGo);
                var btn = partyGo.AddComponent<Button>();
                var img = partyGo.AddComponent<Image>();
                var txtGo = new GameObject("Text");
                _createdObjects.Add(txtGo);
                txtGo.transform.SetParent(partyGo.transform);
                var txt = txtGo.AddComponent<TextMeshProUGUI>();

                _controller.partyMemberButtons[i] = btn;
                _controller.partyMemberTexts[i] = txt;
            }

            var confirmGo = new GameObject("ConfirmButton");
            _createdObjects.Add(confirmGo);
            _controller.confirmButton = confirmGo.AddComponent<Button>();
            confirmGo.AddComponent<Image>();

            // Setup Info Panel
            var coreGo = new GameObject("CoreStats");
            _createdObjects.Add(coreGo);
            _controller.coreStatsText = coreGo.AddComponent<TextMeshProUGUI>();

            var resGo = new GameObject("Resistances");
            _createdObjects.Add(resGo);
            _controller.resistancesText = resGo.AddComponent<TextMeshProUGUI>();

            var perfGo = new GameObject("Perfections");
            _createdObjects.Add(perfGo);
            _controller.perfectionsContainer = perfGo.AddComponent<RectTransform>();

            var impGo = new GameObject("Imperfections");
            _createdObjects.Add(impGo);
            _controller.imperfectionsContainer = impGo.AddComponent<RectTransform>();

            var perfectionUIItemPrefabGo = new GameObject("PerfectionItemPrefab");
            _createdObjects.Add(perfectionUIItemPrefabGo);
            perfectionUIItemPrefabGo.AddComponent<TextMeshProUGUI>();
            perfectionUIItemPrefabGo.AddComponent<RectTransform>();
            _controller.perfectionUIItemPrefab = perfectionUIItemPrefabGo;

            var imperfectionUIItemPrefabGo = new GameObject("ImperfectionItemPrefab");
            _createdObjects.Add(imperfectionUIItemPrefabGo);
            imperfectionUIItemPrefabGo.AddComponent<TextMeshProUGUI>();
            imperfectionUIItemPrefabGo.AddComponent<RectTransform>();
            _controller.imperfectionUIItemPrefab = imperfectionUIItemPrefabGo;

            var skillsContainerGo = new GameObject("SkillsContainer");
            _createdObjects.Add(skillsContainerGo);
            _controller.skillsPanelContainer = skillsContainerGo.transform;

            var skillPrefabGo = new GameObject("SkillPrefab");
            _createdObjects.Add(skillPrefabGo);
            skillPrefabGo.AddComponent<SkillTooltipTrigger>();
            var skillPrefabTxtGo = new GameObject("Text");
            skillPrefabTxtGo.transform.SetParent(skillPrefabGo.transform);
            skillPrefabTxtGo.AddComponent<TextMeshProUGUI>();
            _controller.skillListItemPrefab = skillPrefabGo;
        }

        [TearDown]
        public void Teardown()
        {
            RunSessionManager.Clear();
            GameDatabase.SetInstanceForTesting(null);

            foreach (var go in _createdObjects)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            foreach (var asset in _createdAssets)
            {
                if (asset != null && !UnityEditor.EditorUtility.IsPersistent(asset))
                {
                    Object.DestroyImmediate(asset);
                }
            }

            ScriptableObject.DestroyImmediate(_marionetteDb);
            ScriptableObject.DestroyImmediate(_traitDb);
            ScriptableObject.DestroyImmediate(_globalConfig);
            ScriptableObject.DestroyImmediate(_charCecilia);
            ScriptableObject.DestroyImmediate(_charOther);
            if (_gameDatabase != null) ScriptableObject.DestroyImmediate(_gameDatabase);
        }

        [Test]
        public void InitializePartyMembers_CeciliaPartyMember_CeciliaSlotIsUninteractable()
        {
            // Arrange: Setup Cecilia in party index 0
            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo { character = _charCecilia, equippedSkills = new List<SkillData>() }
            };

            // Act: Start controller
            // Call Start/Awake manually via reflection or just call the methods directly
            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            // Assert: index 0 (Cecilia) should be uninteractable
            Assert.IsFalse(_controller.partyMemberButtons[0].interactable, "Cecilia's party button slot should be uninteractable.");
            Assert.AreEqual("Cecilia", _controller.partyMemberTexts[0].text);

            // Check index 1 (Empty Slot) is interactable
            Assert.IsTrue(_controller.partyMemberButtons[1].interactable, "Empty party button slot should be interactable.");
            Assert.AreEqual("Empty Slot", _controller.partyMemberTexts[1].text);
        }

        [Test]
        public void InitializePartyMembers_OtherPartyMember_SlotIsInteractable()
        {
            // Arrange: Setup Other Hero in party index 0
            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo { character = _charOther, equippedSkills = new List<SkillData>() }
            };

            // Act
            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            // Assert
            Assert.IsTrue(_controller.partyMemberButtons[0].interactable, "Other hero's party button slot should be interactable.");
            Assert.AreEqual("Other Hero", _controller.partyMemberTexts[0].text);
        }

        [Test]
        public void OnPartyMemberClicked_CeciliaClickedProgrammatically_DoesNotSelectCecilia()
        {
            // Arrange
            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo { character = _charCecilia, equippedSkills = new List<SkillData>() }
            };

            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            // Act: programmatically click Cecilia slot
            var onPartyMemberClickedMethod = typeof(MarionetteSelectionController).GetMethod("OnPartyMemberClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onPartyMemberClickedMethod.Invoke(_controller, new object[] { 0 });

            // Assert: selected party member index remains -1 (or doesn't change to 0)
            var selectedPartyMemberIndexField = typeof(MarionetteSelectionController).GetField("_selectedPartyMemberIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int selectedIndex = (int)selectedPartyMemberIndexField.GetValue(_controller);

            Assert.AreEqual(-1, selectedIndex, "Should not be able to select Cecilia.");
        }

        [Test]
        public void OnConfirmClicked_CeciliaSelectedProgrammatically_DoesNotSwapCecilia()
        {
            // Arrange: Force selection of Cecilia programmatically to test ultimate safety guard
            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo { character = _charCecilia, equippedSkills = new List<SkillData>() }
            };

            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            // Force selected party member to 0 (Cecilia) via reflection
            var selectedPartyMemberIndexField = typeof(MarionetteSelectionController).GetField("_selectedPartyMemberIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            selectedPartyMemberIndexField.SetValue(_controller, 0);

            // Select choice 0
            var selectedChoiceIndexField = typeof(MarionetteSelectionController).GetField("_selectedChoiceIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            selectedChoiceIndexField.SetValue(_controller, 0);

            // Act: Confirm
            var onConfirmClickedMethod = typeof(MarionetteSelectionController).GetMethod("OnConfirmClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onConfirmClickedMethod.Invoke(_controller, null);

            // Assert: Cecilia is still in the party
            Assert.AreEqual(_charCecilia, RunSessionManager.CurrentParty[0].character, "Cecilia should not have been swapped out.");
        }

        [Test]
        public void UpdateInfoPanel_SetsStatsAndInstantiatesSkills()
        {
            // Arrange
            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo { character = _charOther, currentLevel = 1, equippedSkills = new List<SkillData>(), perfections = new List<TraitData>(), imperfections = new List<TraitData>() }
            };
            
            // Add a skill to the pool so it populates
            var skill = ScriptableObject.CreateInstance<SkillData>();
            skill.displayName = "Test Skill";
            RunSessionManager.CurrentParty[0].equippedSkills.Add(skill);

            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            // Act: programmatically click Other Hero slot
            var onPartyMemberClickedMethod = typeof(MarionetteSelectionController).GetMethod("OnPartyMemberClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onPartyMemberClickedMethod.Invoke(_controller, new object[] { 0 });

            // Assert
            Assert.IsNotNull(_controller.coreStatsText, "coreStatsText is null");
            Assert.IsNotNull(_controller.coreStatsText.text, "coreStatsText.text is null");
            Assert.IsTrue(_controller.coreStatsText.text.Contains("Attack:"), "Core stats text should contain Attack");

            Assert.IsNotNull(_controller.resistancesText, "resistancesText is null");
            Assert.IsNotNull(_controller.resistancesText.text, "resistancesText.text is null");
            Assert.IsTrue(_controller.resistancesText.text.Contains("Bleed Res:"), "Resistances text should contain Bleed Res");
            
            // Check skill instantiation
            Assert.IsNotNull(_controller.skillsPanelContainer, "skillsPanelContainer is null");
            Assert.AreEqual(1, _controller.skillsPanelContainer.childCount, "Skill panel container should have 1 child");
            var label = _controller.skillsPanelContainer.GetChild(0).GetComponentInChildren<TextMeshProUGUI>();
            Assert.IsNotNull(label, "Label should not be null");
            Assert.AreEqual("Test Skill", label.text);

            ScriptableObject.DestroyImmediate(skill);
        }

        [Test]
        public void UpdateInfoPanel_DisplaysEffectiveStatsFromTraits()
        {
            var perf = ScriptableObject.CreateInstance<TraitData>();
            perf.traitId = "perf_spd_plus_4";
            perf.traitType = TraitType.Perfection;
            perf.effectStrategies = new List<TraitEffectStrategy>
            {
                new Nevergreen.Combat.StatModifierTraitStrategy
                {
                    targetStat = StatTarget.Speed,
                    amplitudeType = Nevergreen.Combat.AmplitudeType.Flat,
                    amount = 4
                }
            };

            RunSessionManager.CurrentParty = new List<PartyMemberInfo>
            {
                new PartyMemberInfo
                {
                    character = _charOther,
                    currentLevel = 1,
                    equippedSkills = new List<SkillData>(),
                    perfections = new List<TraitData> { perf },
                    imperfections = new List<TraitData>()
                }
            };

            int expectedSpeed = _charOther.GetStatsForLevel(1).speed + 4;

            var startMethod = typeof(MarionetteSelectionController).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startMethod.Invoke(_controller, null);

            var onPartyMemberClickedMethod = typeof(MarionetteSelectionController).GetMethod("OnPartyMemberClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onPartyMemberClickedMethod.Invoke(_controller, new object[] { 0 });

            StringAssert.Contains($"Speed: {expectedSpeed}", _controller.coreStatsText.text);

            ScriptableObject.DestroyImmediate(perf);
        }

        private TrinketData CreateMockTrinket(string id, bool cannotBeRemoved = false)
        {
            var trinket = ScriptableObject.CreateInstance<TrinketData>();
            trinket.trinketId = id;
            trinket.displayName = id;
            trinket.cannotBeRemoved = cannotBeRemoved;
            _createdAssets.Add(trinket);
            return trinket;
        }

        private void ConfirmSelectionWithChoice(PartyMemberInfo choice, int partySlotIndex)
        {
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            typeof(MarionetteSelectionController).GetMethod("Start", flags).Invoke(_controller, null);
            typeof(MarionetteSelectionController).GetField("_currentChoices", flags).SetValue(_controller, new List<PartyMemberInfo> { choice });
            typeof(MarionetteSelectionController).GetField("_selectedChoiceIndex", flags).SetValue(_controller, 0);
            typeof(MarionetteSelectionController).GetField("_selectedPartyMemberIndex", flags).SetValue(_controller, partySlotIndex);
            typeof(MarionetteSelectionController).GetMethod("OnConfirmClicked", flags).Invoke(_controller, null);
        }

        [Test]
        public void OnConfirmClicked_ReplaceMember_TransfersAllEquippedTrinkets()
        {
            var trinketA = CreateMockTrinket("trinket_a");
            var trinketB = CreateMockTrinket("trinket_b");
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { trinketA, trinketB }
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.AreSame(replacement, RunSessionManager.CurrentParty[0]);
            Assert.AreEqual(2, replacement.equippedTrinkets.Count);
            Assert.AreSame(trinketA, replacement.equippedTrinkets[0]);
            Assert.AreSame(trinketB, replacement.equippedTrinkets[1]);
        }

        [Test]
        public void OnConfirmClicked_ReplaceMember_PreservesSlotLayoutWithNullGap()
        {
            var trinketB = CreateMockTrinket("trinket_b");
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { null, trinketB }
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.AreSame(replacement, RunSessionManager.CurrentParty[0]);
            Assert.AreEqual(2, replacement.equippedTrinkets.Count);
            Assert.IsNull(replacement.equippedTrinkets[0]);
            Assert.AreSame(trinketB, replacement.equippedTrinkets[1]);
        }

        [Test]
        public void OnConfirmClicked_ReplaceMember_DoesNotTransferCursedTrinket()
        {
            var cursedA = CreateMockTrinket("trinket_cursed_a", cannotBeRemoved: true);
            var normalB = CreateMockTrinket("trinket_normal_b", cannotBeRemoved: false);
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { cursedA, normalB }
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.AreSame(replacement, RunSessionManager.CurrentParty[0]);
            Assert.AreEqual(2, replacement.equippedTrinkets.Count);
            Assert.IsNull(replacement.equippedTrinkets[0], "Cursed trinket should not be transferred.");
            Assert.AreSame(normalB, replacement.equippedTrinkets[1], "Removable trinket should keep its slot.");
        }

        [Test]
        public void OnConfirmClicked_ReplaceMember_AllCursedTrinkets_NewMemberHasNoActiveTrinkets()
        {
            var cursedA = CreateMockTrinket("trinket_cursed_a", cannotBeRemoved: true);
            var cursedB = CreateMockTrinket("trinket_cursed_b", cannotBeRemoved: true);
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { cursedA, cursedB }
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.AreSame(replacement, RunSessionManager.CurrentParty[0]);
            Assert.IsFalse(replacement.equippedTrinkets.Exists(t => t != null), "Replacement should have no active trinkets when all outgoing trinkets are cursed.");
        }

        [Test]
        public void OnConfirmClicked_ReplaceMember_UsesIndependentListInstance()
        {
            var trinketA = CreateMockTrinket("trinket_a");
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { trinketA }
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.IsFalse(ReferenceEquals(outgoing.equippedTrinkets, replacement.equippedTrinkets));
            Assert.AreEqual(1, replacement.equippedTrinkets.Count);
            Assert.AreSame(trinketA, replacement.equippedTrinkets[0]);
        }

        [Test]
        public void OnConfirmClicked_ReplaceMemberWithNoTrinkets_NewMemberHasNoTrinkets()
        {
            var outgoing = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData>()
            };
            var replacement = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { outgoing };

            ConfirmSelectionWithChoice(replacement, 0);

            Assert.AreSame(replacement, RunSessionManager.CurrentParty[0]);
            Assert.AreEqual(0, replacement.equippedTrinkets.Count);
        }

        [Test]
        public void OnConfirmClicked_EmptySlot_AddsMemberWithoutTrinkets()
        {
            var trinketA = CreateMockTrinket("trinket_a");
            var existingMember = new PartyMemberInfo
            {
                character = _charOther,
                equippedTrinkets = new List<TrinketData> { trinketA }
            };
            var addedMember = new PartyMemberInfo { character = _charOther };
            RunSessionManager.CurrentParty = new List<PartyMemberInfo> { existingMember };

            ConfirmSelectionWithChoice(addedMember, 1);

            Assert.AreEqual(2, RunSessionManager.CurrentParty.Count);
            Assert.AreSame(addedMember, RunSessionManager.CurrentParty[1]);
            Assert.AreEqual(0, addedMember.equippedTrinkets.Count);
            Assert.AreSame(trinketA, existingMember.equippedTrinkets[0]);
        }
    }
}
