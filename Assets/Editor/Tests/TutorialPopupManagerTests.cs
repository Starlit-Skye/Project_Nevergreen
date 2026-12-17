using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Nevergreen.Combat;
using Nevergreen.Data;
using Nevergreen.UI;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class TutorialPopupManagerTests
    {
        private string _testRunSavePath;
        private string _testProfileSavePath;
        private bool _hadPreviousTutorialMode;
        private int _previousTutorialModeRaw;

        private GameObject _canvasGo;
        private Canvas _canvas;
        private GameObject _popupPrefabGo;
        private GameObject _managerGo;
        private TutorialPopupManager _manager;

        private readonly List<Object> _transientObjects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _testRunSavePath = Path.Combine(Application.temporaryCachePath, "test_tutorial_run.dat");
            _testProfileSavePath = Path.Combine(Application.temporaryCachePath, "test_tutorial_profile.dat");
            SaveManager.SetSavePathsForTesting(_testRunSavePath, _testProfileSavePath);

            if (File.Exists(_testRunSavePath)) File.Delete(_testRunSavePath);
            if (File.Exists(_testProfileSavePath)) File.Delete(_testProfileSavePath);

            _hadPreviousTutorialMode = PlayerPrefs.HasKey(PlayerGameSettings.TutorialDisplayModeKey);
            if (_hadPreviousTutorialMode)
            {
                _previousTutorialModeRaw = PlayerPrefs.GetInt(PlayerGameSettings.TutorialDisplayModeKey);
            }
            PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);

            RunSessionManager.ClearAll();

            // Create Screen-Space UI Canvas
            _canvasGo = new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas));
            _canvas = _canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _transientObjects.Add(_canvasGo);

            // Create transient popup prefab template (not parented under UICanvas)
            _popupPrefabGo = CreatePopupPrefabTemplate();
            _transientObjects.Add(_popupPrefabGo);

            // Create manager with all 9 supported tutorial data assets
            _manager = CreateManager(CreateAllSupportedTutorialData(), _popupPrefabGo);
        }

        [TearDown]
        public void TearDown()
        {
            if (_manager != null)
            {
                InvokePrivateMethod(_manager, "OnDisable");
                InvokePrivateMethod(_manager, "OnDestroy");
            }

            // Clear singleton field safely
            SetStaticPrivateField(typeof(TutorialPopupManager), "_instance", null);

            for (int i = _transientObjects.Count - 1; i >= 0; i--)
            {
                var obj = _transientObjects[i];
                if (obj != null && !EditorUtility.IsPersistent(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _transientObjects.Clear();

            if (!string.IsNullOrEmpty(_testRunSavePath) && File.Exists(_testRunSavePath))
                File.Delete(_testRunSavePath);
            if (!string.IsNullOrEmpty(_testProfileSavePath) && File.Exists(_testProfileSavePath))
                File.Delete(_testProfileSavePath);

            SaveManager.SetSavePathsForTesting(null, null);
            if (_hadPreviousTutorialMode)
            {
                PlayerPrefs.SetInt(PlayerGameSettings.TutorialDisplayModeKey, _previousTutorialModeRaw);
                PlayerPrefs.Save();
            }
            else
            {
                PlayerPrefs.DeleteKey(PlayerGameSettings.TutorialDisplayModeKey);
            }
            RunSessionManager.ClearAll();
            GameDatabase.SetInstanceForTesting(null);
        }

        // -------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------

        private GameObject CreatePopupPrefabTemplate()
        {
            var root = new GameObject("TutorialPopupPrefab", typeof(RectTransform));
            var controller = root.AddComponent<TutorialUIController>();

            var titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.transform.SetParent(root.transform, false);
            var titleText = titleGo.AddComponent<TextMeshProUGUI>();

            var bodyGo = new GameObject("Body", typeof(RectTransform));
            bodyGo.transform.SetParent(root.transform, false);
            var bodyText = bodyGo.AddComponent<TextMeshProUGUI>();

            var closeGo = new GameObject("CloseButton", typeof(RectTransform));
            closeGo.transform.SetParent(root.transform, false);
            var closeButton = closeGo.AddComponent<Button>();

            SetPrivateField(controller, "titleText", titleText);
            SetPrivateField(controller, "bodyText", bodyText);
            SetPrivateField(controller, "closeButton", closeButton);

            return root;
        }

        private TutorialPopUpData CreateTutorialData(string id, string title, string text, TutorialType type = TutorialType.Core)
        {
            var data = ScriptableObject.CreateInstance<TutorialPopUpData>();
            data.id = id;
            data.title = title;
            data.text = text;
            data.type = type;
            _transientObjects.Add(data);
            return data;
        }

        private List<TutorialPopUpData> CreateAllSupportedTutorialData()
        {
            return new List<TutorialPopUpData>
            {
                CreateTutorialData(TutorialIds.Combat, "Combat", "Combat body", TutorialType.Core),
                CreateTutorialData(TutorialIds.ProtectCecilia, "Protect Cecilia", "Protect CC body", TutorialType.Core),
                CreateTutorialData(TutorialIds.Formation, "Formation", "Formation body", TutorialType.Core),
                CreateTutorialData(TutorialIds.PartyManagement, "Party Management", "Party Management body", TutorialType.Core),
                CreateTutorialData(TutorialIds.Piles, "Piles", "Piles body", TutorialType.Core),
                CreateTutorialData(TutorialIds.Exhaustion, "Exhaustion", "Exhaustion body", TutorialType.Core),
                CreateTutorialData(TutorialIds.FocusOnDamage, "Focus on Damage", "Focus on Damage body", TutorialType.Extra),
                CreateTutorialData(TutorialIds.SustainYourParty, "Sustain Your Party", "Sustain body", TutorialType.Extra),
                CreateTutorialData(TutorialIds.ScrapRooms, "Chart Your Course Carefully", "Scrap Rooms body", TutorialType.Extra),
                CreateTutorialData(TutorialIds.StrongSynergies, "Experiment with Your Party Composition", "Strong Synergies body", TutorialType.Extra),
                CreateTutorialData(TutorialIds.HighThreatTargets, "High Threat Targets", "High Threat Targets body", TutorialType.Extra),
                CreateTutorialData(TutorialIds.StatusEffects, "Status Effects", "Status Effects body", TutorialType.Extra)
            };
        }

        private TutorialPopupManager CreateManager(List<TutorialPopUpData> dataList, GameObject prefab)
        {
            _managerGo = new GameObject("TutorialPopupManager");
            _transientObjects.Add(_managerGo);

            var manager = _managerGo.AddComponent<TutorialPopupManager>();
            SetPrivateField(manager, "tutorials", dataList);
            SetPrivateField(manager, "popupPrefab", prefab);

            // Reset singleton so Awake registers this fresh instance
            SetStaticPrivateField(typeof(TutorialPopupManager), "_instance", null);
            InvokePrivateMethod(manager, "Awake");
            InvokePrivateMethod(manager, "OnEnable");

            return manager;
        }

        private TutorialUIController[] GetActivePopupsInCanvas()
        {
            return _canvasGo.GetComponentsInChildren<TutorialUIController>(true);
        }

        private string GetPopupTitle(TutorialUIController controller)
        {
            var tmp = GetPrivateField<TMP_Text>(controller, "titleText");
            return tmp != null ? tmp.text : null;
        }

        private string GetPopupBody(TutorialUIController controller)
        {
            var tmp = GetPrivateField<TMP_Text>(controller, "bodyText");
            return tmp != null ? tmp.text : null;
        }

        private void ClickClose(TutorialUIController controller)
        {
            var btn = GetPrivateField<Button>(controller, "closeButton");
            Assert.IsNotNull(btn, "Popup closeButton should be assigned.");
            btn.onClick.Invoke();
        }

        private BattleSystem CreateBattleSystem(out AnimationQueueProcessor animQueue)
        {
            var go = new GameObject("TestBattleSystem");
            _transientObjects.Add(go);

            animQueue = go.AddComponent<AnimationQueueProcessor>();
            var battle = go.AddComponent<BattleSystem>();
            battle.animationQueue = animQueue;
            return battle;
        }

        private CombatCharacter CreateCombatCharacter(string charId, Team team, int maxHP)
        {
            var go = new GameObject($"Char_{charId}");
            _transientObjects.Add(go);

            var data = ScriptableObject.CreateInstance<CharacterData>();
            data.characterId = charId;
            data.displayName = charId;
            _transientObjects.Add(data);

            var cc = go.AddComponent<CombatCharacter>();
            cc.characterData = data;
            cc.team = team;
            cc.baseStats = new CombatStats { maxHP = maxHP };
            cc.currentHP = maxHP;
            return cc;
        }

        private void PopulateParty(int count)
        {
            RunSessionManager.CurrentParty.Clear();
            for (int i = 0; i < count; i++)
            {
                var data = ScriptableObject.CreateInstance<CharacterData>();
                data.characterId = i == 0 ? "ceci" : $"marionette_{i}";
                data.displayName = data.characterId;
                _transientObjects.Add(data);

                RunSessionManager.CurrentParty.Add(new PartyMemberInfo { character = data });
            }
        }

        private void MarkTutorialSeenInManager(params string[] ids)
        {
            var seenSet = GetPrivateField<HashSet<string>>(_manager, "_seenTutorialIds");
            foreach (var id in ids)
            {
                seenSet.Add(id);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Could not find private field '{fieldName}' on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"Could not find private field '{fieldName}' on {target.GetType().Name}.");
            return (T)field.GetValue(target);
        }

        private static void SetStaticPrivateField(System.Type type, string fieldName, object value)
        {
            var field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, $"Could not find static field '{fieldName}' on {type.Name}.");
            field.SetValue(null, value);
        }

        private static void InvokePrivateMethod(object target, string methodName, params object[] args)
        {
            var method = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, $"Could not find private method '{methodName}' on {target.GetType().Name}.");
            method.Invoke(target, args);
        }

        private static void SetPrivateAutoProperty(object target, string propertyName, object value)
        {
            var prop = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(prop, $"Could not find property '{propertyName}' on {target.GetType().Name}.");
            prop.SetValue(target, value);
        }

        private static void SimulateBattleStarted(BattleSystem battle, List<CombatCharacter> players, List<CombatCharacter> enemies)
        {
            SetPrivateField(battle, "_playerTeam", players);
            SetPrivateField(battle, "_enemyTeam", enemies);
            SetPrivateAutoProperty(battle, "CurrentState", BattleState.RoundStart);

            var evtField = typeof(BattleSystem).GetField("OnBattleStarted", BindingFlags.NonPublic | BindingFlags.Instance);
            var del = evtField?.GetValue(battle) as System.Action;
            del?.Invoke();
        }

        private static void SimulateWaitingForPlayerInput(BattleSystem battle)
        {
            SetPrivateField(battle, "_waitingForPlayerInput", true);
            var evtField = typeof(BattleSystem).GetField("OnWaitingForPlayerInput", BindingFlags.NonPublic | BindingFlags.Instance);
            var del = evtField?.GetValue(battle) as System.Action;
            del?.Invoke();
        }

        private static void SimulateBattleEnded(BattleSystem battle, BattleOutcome outcome)
        {
            SetPrivateAutoProperty(battle, "CurrentState", BattleState.BattleEnd);
            var evtField = typeof(BattleSystem).GetField("OnBattleEnded", BindingFlags.NonPublic | BindingFlags.Instance);
            var del = evtField?.GetValue(battle) as System.Action<BattleOutcome>;
            del?.Invoke(outcome);
        }

        private static void SimulateMarionetteSelectionOpened()
        {
            var evtField = typeof(MarionetteSelectionController).GetField("OnSelectionOpened", BindingFlags.NonPublic | BindingFlags.Static);
            var del = evtField?.GetValue(null) as System.Action;
            del?.Invoke();
        }

        // -------------------------------------------------------------------
        // Core Queue, Display, and Seen-Once Tests
        // -------------------------------------------------------------------

        [Test]
        public void RequestTutorial_UnknownId_IsIgnored()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "[TutorialPopupManager] Tutorial ID 'TUT_DOES_NOT_EXIST' is not registered in TutorialPopupManager.");

            _manager.RequestTutorial("TUT_DOES_NOT_EXIST");

            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial("TUT_DOES_NOT_EXIST"));
        }

        [Test]
        public void RequestTutorial_ValidId_InstantiatesCenteredPopupWithTitleAndBody()
        {
            _manager.RequestTutorial(TutorialIds.Combat);

            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Combat", GetPopupTitle(popups[0]));
            Assert.AreEqual("Combat body", GetPopupBody(popups[0]));

            var rt = popups[0].GetComponent<RectTransform>();
            Assert.AreEqual(Vector2.zero, rt.anchoredPosition);
            Assert.AreEqual(Vector3.one, rt.localScale);
            Assert.IsTrue(_manager.HasSeenTutorial(TutorialIds.Combat));
        }

        [Test]
        public void RequestTutorial_AlreadySeen_OnlyShowsOnce()
        {
            _manager.RequestTutorial(TutorialIds.Combat);
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);

            ClickClose(popups[0]);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            _manager.RequestTutorial(TutorialIds.Combat);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "A seen tutorial should not display a second time.");
        }

        [Test]
        public void RequestTutorial_MultipleRequests_DisplayFifoOneAtATime()
        {
            _manager.RequestTutorial(TutorialIds.Combat);
            _manager.RequestTutorial(TutorialIds.Formation);
            _manager.RequestTutorial(TutorialIds.Piles);

            // Duplicate request while queued should be ignored
            _manager.RequestTutorial(TutorialIds.Formation);

            var first = GetActivePopupsInCanvas();
            Assert.AreEqual(1, first.Length);
            Assert.AreEqual("Combat", GetPopupTitle(first[0]));

            ClickClose(first[0]);

            var second = GetActivePopupsInCanvas();
            Assert.AreEqual(1, second.Length);
            Assert.AreEqual("Formation", GetPopupTitle(second[0]));

            ClickClose(second[0]);

            var third = GetActivePopupsInCanvas();
            Assert.AreEqual(1, third.Length);
            Assert.AreEqual("Piles", GetPopupTitle(third[0]));

            ClickClose(third[0]);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        // -------------------------------------------------------------------
        // Combat Trigger Tests
        // -------------------------------------------------------------------

        [Test]
        public void BattleStarted_With1PartyMember_ShowsCombatOnly_AfterPlayerRegainsControl()
        {
            PopulateParty(1);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });

            // Battle started, still in RoundStart before player input — must wait
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            SimulateWaitingForPlayerInput(battle);

            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Combat", GetPopupTitle(popups[0]));

            ClickClose(popups[0]);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Formation should not trigger for a 1-member party.");
        }

        [Test]
        public void BattleStarted_With2PartyMembersIncludingCecilia_QueuesCombatThenFormation()
        {
            PopulateParty(2);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var m1 = CreateCombatCharacter("marionette_1", Team.Player, 80);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci, m1 }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);

            var first = GetActivePopupsInCanvas();
            Assert.AreEqual(1, first.Length);
            Assert.AreEqual("Combat", GetPopupTitle(first[0]));

            ClickClose(first[0]);

            var second = GetActivePopupsInCanvas();
            Assert.AreEqual(1, second.Length);
            Assert.AreEqual("Formation", GetPopupTitle(second[0]));
        }

        [Test]
        public void ProtectCecilia_TriggersAt50PercentHP_NotAbove50_AndNotForOtherCharacters()
        {
            PopulateParty(2);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var ally = CreateCombatCharacter("marionette_1", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            // Mark Combat & Formation seen so we isolate ProtectCecilia
            MarkTutorialSeenInManager(TutorialIds.Combat, TutorialIds.Formation);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci, ally }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);

            // Non-Cecilia drops to 40% -> should NOT trigger
            ally.TakeDamage(60);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Cecilia drops to 51% -> should NOT trigger
            ceci.TakeDamage(49);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Cecilia drops to 50% -> triggers!
            ceci.TakeDamage(1);
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Protect Cecilia", GetPopupTitle(popups[0]));

            // Closing and taking further damage should not re-trigger
            ClickClose(popups[0]);
            ceci.TakeDamage(10);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void Piles_TriggersOnceWhenPileSpawnsWithAliveEnemyRemaining()
        {
            PopulateParty(1);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy1 = CreateCombatCharacter("enemy_1", Team.Enemy, 50);
            var enemy2 = CreateCombatCharacter("enemy_2", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy1, enemy2 });
            SimulateWaitingForPlayerInput(battle);

            // Transitioning to Dying should not trigger Piles
            enemy1.state = LifeState.Dying;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Transitioning to Pile with enemy2 still alive triggers Piles
            enemy1.state = LifeState.Pile;
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Piles", GetPopupTitle(popups[0]));

            ClickClose(popups[0]);
            enemy1.state = LifeState.Destroyed;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void Piles_DoesNotTrigger_WhenNoEnemiesRemainAlive()
        {
            PopulateParty(1);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);

            // Only enemy transitions to Pile — no alive enemies remain
            enemy.state = LifeState.Pile;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.Piles));
        }

        [Test]
        public void StatusEffects_TriggersOnceOnSuccessfulApplication_IgnoresResisted()
        {
            PopulateParty(1);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);

            // Resisted status should not trigger
            enemy.TriggerStatusApplied(StatusType.Bleed, false);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Succeeded status triggers
            enemy.TriggerStatusApplied(StatusType.Bleed, true);
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Status Effects", GetPopupTitle(popups[0]));

            // Subsequent status does not re-trigger
            ClickClose(popups[0]);
            ceci.TriggerStatusApplied(StatusType.Stun, true);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        // -------------------------------------------------------------------
        // Run-Level Trigger Tests
        // -------------------------------------------------------------------

        [Test]
        public void Exhaustion_TriggersAt75Percent_IgnoresBelow75OrZeroLimit()
        {
            // Limit 0 -> ignored
            RunSessionManager.ExhaustionLimit = 0;
            RunSessionManager.ExhaustionRound = 5;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Limit 8, Round 5 (62.5%) -> ignored
            RunSessionManager.ExhaustionRound = 0;
            RunSessionManager.ExhaustionLimit = 8;
            RunSessionManager.ExhaustionRound = 5;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Round 6 / 8 = 75% -> triggers!
            RunSessionManager.ExhaustionRound = 6;
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Exhaustion", GetPopupTitle(popups[0]));

            ClickClose(popups[0]);
            RunSessionManager.ExhaustionRound = 7;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void SustainYourParty_TriggersOnHealRoomComplete_IgnoresNonHealRoom()
        {
            var combatRoom = ScriptableObject.CreateInstance<RoomData>();
            combatRoom.roomId = "RD_CombatRoom";
            _transientObjects.Add(combatRoom);

            var healRoom = ScriptableObject.CreateInstance<RoomData>();
            healRoom.roomId = "RD_HealRoom";
            _transientObjects.Add(healRoom);

            // Completing non-heal room does not trigger
            RunSessionManager.CurrentRoomData = combatRoom;
            RunSessionManager.CompleteRoom(new List<RoomData>());
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Completing heal room triggers
            RunSessionManager.CurrentRoomData = healRoom;
            RunSessionManager.CompleteRoom(new List<RoomData>());
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Sustain Your Party", GetPopupTitle(popups[0]));

            // Second heal room does not re-trigger
            ClickClose(popups[0]);
            RunSessionManager.CompleteRoom(new List<RoomData>());
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void VictoryTriggers_PartyManagement_FiresOnRoomComplete_NotOnBattleEnd()
        {
            PopulateParty(2);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var m1 = CreateCombatCharacter("marionette_1", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat, TutorialIds.Formation);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci, m1 }, new List<CombatCharacter> { enemy });

            // Battle ends in Victory — Party Management must NOT appear yet
            SimulateBattleEnded(battle, BattleOutcome.Victory);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Party Management should wait until room selection (RoomComplete).");

            // Room selection appears
            RunSessionManager.CompleteRoom(new List<RoomData>());
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Party Management", GetPopupTitle(popups[0]));
        }

        [Test]
        public void VictoryTriggers_ScrapRooms_FiresOnRoomCompleteFor4PartyMembers_NotOnDefeat()
        {
            PopulateParty(4);
            var battle = CreateBattleSystem(out _);
            var players = new List<CombatCharacter>
            {
                CreateCombatCharacter("ceci", Team.Player, 100),
                CreateCombatCharacter("m1", Team.Player, 100),
                CreateCombatCharacter("m2", Team.Player, 100),
                CreateCombatCharacter("m3", Team.Player, 100)
            };
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, players, new List<CombatCharacter> { enemy });

            // Defeat must NOT record victory
            SimulateBattleEnded(battle, BattleOutcome.Defeat);
            RunSessionManager.CompleteRoom(new List<RoomData>());
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Victory with 4 party members fires Scrap Rooms on RoomComplete
            SimulateBattleStarted(battle, players, new List<CombatCharacter> { enemy });
            SimulateBattleEnded(battle, BattleOutcome.Victory);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            RunSessionManager.CompleteRoom(new List<RoomData>());
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Chart Your Course Carefully", GetPopupTitle(popups[0]));
        }

        // -------------------------------------------------------------------
        // Input-Lock Gate Tests
        // -------------------------------------------------------------------

        [Test]
        public void InputLockGate_WaitsWhileAnimationQueueIsLocked_ShowsOnceUnlocked()
        {
            PopulateParty(1);
            var battle = CreateBattleSystem(out var animQueue);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy1 = CreateCombatCharacter("enemy_1", Team.Enemy, 50);
            var enemy2 = CreateCombatCharacter("enemy_2", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);

            _manager.SubscribeToBattle(battle);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy1, enemy2 });
            SimulateWaitingForPlayerInput(battle);

            // Lock input by enqueueing an animation step
            animQueue.Enqueue(new WaitTimerStep("TestAnim", 1f));
            Assert.IsTrue(animQueue.IsInputLocked);

            // Trigger Piles while animations are playing — must stay queued, not shown
            enemy1.state = LifeState.Pile;
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Popup must not show while animation input lock is active.");

            // Unlock animation queue (simulating all animations finished)
            InvokePrivateMethod(animQueue, "SetInputLocked", false);

            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length, "Queued popup should display immediately once input lock clears.");
            Assert.AreEqual("Piles", GetPopupTitle(popups[0]));
        }

        // -------------------------------------------------------------------
        // Profile Persistence Tests
        // -------------------------------------------------------------------

        [Test]
        public void Persistence_SeenTutorialIdsRoundTripThroughProfileSave_AndPreserveBossChances()
        {
            // Seed existing boss chances in profile
            RunSessionManager.BossFormationChances["boss_alpha"] = 0.7f;
            SaveManager.SaveProfile();

            // Trigger a tutorial so it is marked seen and saved to profile
            _manager.RequestTutorial(TutorialIds.Combat);
            Assert.IsTrue(_manager.HasSeenTutorial(TutorialIds.Combat));

            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            ClickClose(popups[0]);

            // Simulate application restart: tear down manager and clear in-memory caches
            InvokePrivateMethod(_manager, "OnDisable");
            InvokePrivateMethod(_manager, "OnDestroy");
            Object.DestroyImmediate(_managerGo);
            _manager = null;
            _managerGo = null;

            RunSessionManager.ClearAll();

            // Recreate manager (loads profile on Awake)
            _manager = CreateManager(CreateAllSupportedTutorialData(), _popupPrefabGo);

            Assert.IsTrue(_manager.HasSeenTutorial(TutorialIds.Combat), "Seen tutorial ID should persist across restarts.");
            Assert.AreEqual(0.7f, RunSessionManager.BossFormationChances["boss_alpha"], 0.001f, "Saving seen tutorials must preserve bossChances.");

            // Requesting the already-seen tutorial should NOT display it
            _manager.RequestTutorial(TutorialIds.Combat);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Saving boss chances while TutorialPopupManager.Instance is null must preserve seenTutorialIds on disk
            InvokePrivateMethod(_manager, "OnDisable");
            InvokePrivateMethod(_manager, "OnDestroy");
            Object.DestroyImmediate(_managerGo);
            _manager = null;
            _managerGo = null;

            RunSessionManager.BossFormationChances["boss_alpha"] = 0.6f;
            SaveManager.SaveProfile();

            var reloadedProfile = SaveManager.LoadProfile();
            Assert.IsNotNull(reloadedProfile);
            Assert.Contains(TutorialIds.Combat, reloadedProfile.seenTutorialIds);
        }

        // -------------------------------------------------------------------
        // Tutorials 7, 10, and 11 Tests
        // -------------------------------------------------------------------

        [Test]
        public void FocusOnDamage_TriggersOnceOnFirstMarionetteSelection()
        {
            SaveManager.IncrementRunCount(); // Run 1

            SimulateMarionetteSelectionOpened();
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Focus on Damage", GetPopupTitle(popups[0]));

            // Closing should not show Strong Synergies on Run 1
            ClickClose(popups[0]);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);

            // Second selection in Run 1 does not re-trigger Focus on Damage
            SimulateMarionetteSelectionOpened();
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void StrongSynergies_DoesNotTriggerOnRun1_TriggersOnceOnRun2MarionetteSelection()
        {
            // Run 1: mark Focus on Damage seen, verify Strong Synergies does NOT fire
            SaveManager.IncrementRunCount();
            MarkTutorialSeenInManager(TutorialIds.FocusOnDamage);

            SimulateMarionetteSelectionOpened();
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Strong Synergies should not trigger on run 1.");

            // Run 2: triggers Strong Synergies
            SaveManager.IncrementRunCount();
            Assert.AreEqual(2, SaveManager.GetRunCount());

            SimulateMarionetteSelectionOpened();
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Experiment with Your Party Composition", GetPopupTitle(popups[0]));

            // Does not repeat on subsequent selection
            ClickClose(popups[0]);
            SimulateMarionetteSelectionOpened();
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        [Test]
        public void HighThreatTargets_TriggersAtStartOfCombatAfter2MidGameRooms()
        {
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            var combatConfig = ScriptableObject.CreateInstance<CombatConfig>();
            combatConfig.roomTierMappings = new List<RoomTierMapping>
            {
                new RoomTierMapping { roomCount = 1, tier = EnemyEncounterTier.Trivial },
                new RoomTierMapping { roomCount = 5, tier = EnemyEncounterTier.EarlyGame },
                new RoomTierMapping { roomCount = 8, tier = EnemyEncounterTier.MidGame },
                new RoomTierMapping { roomCount = 13, tier = EnemyEncounterTier.LateGame },
                new RoomTierMapping { roomCount = 20, tier = EnemyEncounterTier.Boss }
            };
            SetPrivateField(db, "combatConfig", combatConfig);
            GameDatabase.SetInstanceForTesting(db);
            _transientObjects.Add(db);
            _transientObjects.Add(combatConfig);

            Assert.AreEqual(8, combatConfig.GetStartRoomForTier(EnemyEncounterTier.MidGame));

            PopulateParty(1);
            var battle = CreateBattleSystem(out _);
            var ceci = CreateCombatCharacter("ceci", Team.Player, 100);
            var enemy = CreateCombatCharacter("enemy_1", Team.Enemy, 50);

            MarkTutorialSeenInManager(TutorialIds.Combat);
            _manager.SubscribeToBattle(battle);

            // Room 9 = 2nd MidGame room (only 1 completed) -> should NOT trigger
            RunSessionManager.RoomProgression = 9;
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Should not trigger before 2 mid-game rooms have finished.");

            // Room 10 = start of 3rd MidGame combat (after 2 mid-game rooms) -> triggers once player regains control
            RunSessionManager.RoomProgression = 10;
            SetPrivateField(battle, "_waitingForPlayerInput", false);
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length, "Should wait until player regains input control.");

            SimulateWaitingForPlayerInput(battle);
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("High Threat Targets", GetPopupTitle(popups[0]));

            // Should not re-trigger on room 11
            ClickClose(popups[0]);
            RunSessionManager.RoomProgression = 11;
            SimulateBattleStarted(battle, new List<CombatCharacter> { ceci }, new List<CombatCharacter> { enemy });
            SimulateWaitingForPlayerInput(battle);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
        }

        // -------------------------------------------------------------------
        // TutorialDisplayMode Setting Filter Tests
        // -------------------------------------------------------------------

        [Test]
        public void TutorialDisplayMode_None_DisplaysNothingAndDoesNotMarkSeen()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;

            _manager.RequestTutorial(TutorialIds.Combat);        // Core
            _manager.RequestTutorial(TutorialIds.FocusOnDamage); // Extra

            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.Combat));
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.FocusOnDamage));
        }

        [Test]
        public void TutorialDisplayMode_Core_DisplaysOnlyCoreAndKeepsExtraUnseen()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Core;

            _manager.RequestTutorial(TutorialIds.FocusOnDamage); // Extra -> skipped
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.FocusOnDamage));

            _manager.RequestTutorial(TutorialIds.Combat); // Core -> shown
            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Combat", GetPopupTitle(popups[0]));
            Assert.IsTrue(_manager.HasSeenTutorial(TutorialIds.Combat));
        }

        [Test]
        public void TutorialDisplayMode_Extra_DisplaysBothCoreAndExtra()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;

            _manager.RequestTutorial(TutorialIds.Combat);
            _manager.RequestTutorial(TutorialIds.FocusOnDamage);

            var first = GetActivePopupsInCanvas();
            Assert.AreEqual(1, first.Length);
            Assert.AreEqual("Combat", GetPopupTitle(first[0]));

            ClickClose(first[0]);

            var second = GetActivePopupsInCanvas();
            Assert.AreEqual(1, second.Length);
            Assert.AreEqual("Focus on Damage", GetPopupTitle(second[0]));
        }

        [Test]
        public void TutorialDisplayMode_SwitchFromNoneToExtra_AllowsPreviouslySkippedTutorialToShow()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;
            _manager.RequestTutorial(TutorialIds.FocusOnDamage);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.FocusOnDamage));

            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;
            _manager.RequestTutorial(TutorialIds.FocusOnDamage);

            var popups = GetActivePopupsInCanvas();
            Assert.AreEqual(1, popups.Length);
            Assert.AreEqual("Focus on Damage", GetPopupTitle(popups[0]));
            Assert.IsTrue(_manager.HasSeenTutorial(TutorialIds.FocusOnDamage));
        }

        [Test]
        public void TutorialDisplayMode_ChangedToNoneWhileQueued_DropsQueuedPopupWithoutMarkingSeen()
        {
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.Extra;

            // Show first popup and queue a second behind it
            _manager.RequestTutorial(TutorialIds.Combat);
            _manager.RequestTutorial(TutorialIds.FocusOnDamage);

            var first = GetActivePopupsInCanvas();
            Assert.AreEqual(1, first.Length);
            Assert.AreEqual("Combat", GetPopupTitle(first[0]));

            // Change setting to None before closing the active popup
            PlayerGameSettings.TutorialDisplayMode = TutorialDisplayMode.None;

            // Active popup remains until dismissed, then queued popup is dropped
            ClickClose(first[0]);
            Assert.AreEqual(0, GetActivePopupsInCanvas().Length);
            Assert.IsFalse(_manager.HasSeenTutorial(TutorialIds.FocusOnDamage));
        }
    }
}

