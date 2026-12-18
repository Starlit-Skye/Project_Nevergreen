using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.UI
{
    /// <summary>
    /// Persistent event-driven manager that listens to run and combat events,
    /// queues unseen tutorial popups, and displays them one at a time once the
    /// player has input control (all combat animations finished).
    /// </summary>
    public class TutorialPopupManager : MonoBehaviour
    {
        private static TutorialPopupManager _instance;
        public static TutorialPopupManager Instance => _instance;

        [Header("Tutorial Data")]
        [Tooltip("All TutorialPopUpData assets available to this manager.")]
        [SerializeField] private List<TutorialPopUpData> tutorials = new List<TutorialPopUpData>();

        [Header("UI")]
        [Tooltip("Tutorial popup UI prefab containing a TutorialUIController component.")]
        [SerializeField] private GameObject popupPrefab;

        private readonly Dictionary<string, TutorialPopUpData> _tutorialLookup = new Dictionary<string, TutorialPopUpData>();
        private readonly HashSet<string> _seenTutorialIds = new HashSet<string>();
        private readonly Queue<string> _pendingQueue = new Queue<string>();
        private readonly HashSet<string> _queuedIds = new HashSet<string>();
        private readonly HashSet<CombatCharacter> _subscribedCharacters = new HashSet<CombatCharacter>();

        /// <summary>Read-only view of tutorial IDs already seen in this profile.</summary>
        public IReadOnlyCollection<string> SeenTutorialIds => _seenTutorialIds;

        private BattleSystem _activeBattleSystem;
        private AnimationQueueProcessor _subscribedAnimationQueue;
        private TutorialUIController _activePopup;
        private int? _pendingVictoryPartyCount;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                if (Application.isPlaying)
                    Destroy(gameObject);
                else
                    DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            BuildTutorialLookup();
            LoadSeenTutorials();
        }

        private void OnEnable()
        {
            if (_instance != null && _instance != this) return;

            RunSessionManager.OnExhaustionChanged += HandleExhaustionChanged;
            RunSessionManager.RoomComplete += HandleRoomComplete;
            MarionetteSelectionController.OnSelectionOpened += HandleMarionetteSelectionOpened;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            RunSessionManager.OnExhaustionChanged -= HandleExhaustionChanged;
            RunSessionManager.RoomComplete -= HandleRoomComplete;
            MarionetteSelectionController.OnSelectionOpened -= HandleMarionetteSelectionOpened;
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void OnDestroy()
        {
            UnsubscribeFromBattle();

            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Loads seen tutorial IDs from the persisted player profile.
        /// </summary>
        private void LoadSeenTutorials()
        {
            _seenTutorialIds.Clear();
            var profile = SaveManager.LoadProfile();
            if (profile != null && profile.seenTutorialIds != null)
            {
                foreach (var id in profile.seenTutorialIds)
                {
                    if (!string.IsNullOrEmpty(id))
                    {
                        _seenTutorialIds.Add(id);
                    }
                }
            }
        }

        /// <summary>
        /// Rebuilds the internal ID-to-data lookup from the configured tutorials list.
        /// </summary>
        private void BuildTutorialLookup()
        {
            _tutorialLookup.Clear();
            if (tutorials == null) return;

            foreach (var data in tutorials)
            {
                if (data == null) continue;

                if (string.IsNullOrEmpty(data.id))
                {
                    Debug.LogWarning($"[TutorialPopupManager] Tutorial asset '{data.name}' has an empty ID and will be ignored.");
                    continue;
                }

                if (_tutorialLookup.ContainsKey(data.id))
                {
                    Debug.LogWarning($"[TutorialPopupManager] Duplicate tutorial ID '{data.id}' on asset '{data.name}' ignored.");
                    continue;
                }

                _tutorialLookup[data.id] = data;
            }
        }

        /// <summary>
        /// Subscribes to a <see cref="BattleSystem"/> instance for combat-level tutorial triggers.
        /// Safely unsubscribes from any previously tracked battle first.
        /// </summary>
        public void SubscribeToBattle(BattleSystem battleSystem)
        {
            UnsubscribeFromBattle();

            if (battleSystem == null) return;

            _activeBattleSystem = battleSystem;
            _activeBattleSystem.OnBattleStarted += HandleBattleStarted;
            _activeBattleSystem.OnBattleEnded += HandleBattleEnded;
            _activeBattleSystem.OnCharacterSpawned += HandleCharacterSpawned;
            _activeBattleSystem.OnWaitingForPlayerInput += HandleWaitingForPlayerInput;

            SubscribeAnimationQueue(_activeBattleSystem.animationQueue);
            SubscribeBattleTeams(_activeBattleSystem);
        }

        private void UnsubscribeFromBattle()
        {
            if (_activeBattleSystem != null)
            {
                _activeBattleSystem.OnBattleStarted -= HandleBattleStarted;
                _activeBattleSystem.OnBattleEnded -= HandleBattleEnded;
                _activeBattleSystem.OnCharacterSpawned -= HandleCharacterSpawned;
                _activeBattleSystem.OnWaitingForPlayerInput -= HandleWaitingForPlayerInput;
                _activeBattleSystem = null;
            }

            if (_subscribedAnimationQueue != null)
            {
                _subscribedAnimationQueue.OnInputLockChanged -= HandleInputLockChanged;
                _subscribedAnimationQueue = null;
            }

            foreach (var character in _subscribedCharacters)
            {
                if (character != null)
                {
                    character.OnDamageTaken -= HandleCharacterDamageTaken;
                    character.OnStateChanged -= HandleCharacterStateChanged;
                    character.OnStatusApplied -= HandleCharacterStatusApplied;
                }
            }
            _subscribedCharacters.Clear();
        }

        private void SubscribeAnimationQueue(AnimationQueueProcessor queue)
        {
            if (queue == null || queue == _subscribedAnimationQueue) return;

            if (_subscribedAnimationQueue != null)
            {
                _subscribedAnimationQueue.OnInputLockChanged -= HandleInputLockChanged;
            }

            _subscribedAnimationQueue = queue;
            _subscribedAnimationQueue.OnInputLockChanged += HandleInputLockChanged;
        }

        private void SubscribeBattleTeams(BattleSystem battleSystem)
        {
            if (battleSystem == null) return;

            if (battleSystem.PlayerTeam != null)
            {
                foreach (var character in battleSystem.PlayerTeam)
                {
                    SubscribeCharacter(character);
                }
            }

            if (battleSystem.EnemyTeam != null)
            {
                foreach (var character in battleSystem.EnemyTeam)
                {
                    SubscribeCharacter(character);
                }
            }
        }

        private void SubscribeCharacter(CombatCharacter character)
        {
            if (character == null || !_subscribedCharacters.Add(character)) return;

            character.OnDamageTaken += HandleCharacterDamageTaken;
            character.OnStateChanged += HandleCharacterStateChanged;
            character.OnStatusApplied += HandleCharacterStatusApplied;
        }

        /// <summary>
        /// Returns true if the tutorial with the given ID has already been shown in the current profile.
        /// </summary>
        public bool HasSeenTutorial(string id)
        {
            return !string.IsNullOrEmpty(id) && _seenTutorialIds.Contains(id);
        }

        /// <summary>
        /// Requests a tutorial popup by ID. Ignores unknown, already-seen, or already-queued IDs.
        /// Displays immediately if input is unlocked and no popup is active; otherwise queues FIFO.
        /// </summary>
        public void RequestTutorial(string id)
        {
            if (string.IsNullOrEmpty(id)) return;

            if (_tutorialLookup.Count == 0 && tutorials != null && tutorials.Count > 0)
            {
                BuildTutorialLookup();
            }

            if (!_tutorialLookup.TryGetValue(id, out var data) || data == null)
            {
                Debug.LogWarning($"[TutorialPopupManager] Tutorial ID '{id}' is not registered in TutorialPopupManager.");
                return;
            }

            if (!PlayerGameSettings.ShouldDisplayTutorial(data.type)) return;

            if (HasSeenTutorial(id)) return;
            if (_queuedIds.Contains(id)) return;

            _queuedIds.Add(id);
            _pendingQueue.Enqueue(id);

            TryShowNextPopup();
        }

        private bool CanShowPopupNow()
        {
            if (_activePopup != null) return false;

            if (_activeBattleSystem != null)
            {
                if (_activeBattleSystem.animationQueue != null && _activeBattleSystem.animationQueue.IsInputLocked)
                    return false;

                if (_activeBattleSystem.CurrentState != BattleState.Inactive &&
                    _activeBattleSystem.CurrentState != BattleState.BattleEnd &&
                    !_activeBattleSystem.IsWaitingForPlayerInput)
                {
                    return false;
                }
            }

            return true;
        }

        private void TryShowNextPopup()
        {
            while (_pendingQueue.Count > 0 && CanShowPopupNow())
            {
                string nextId = _pendingQueue.Dequeue();
                _queuedIds.Remove(nextId);

                if (HasSeenTutorial(nextId)) continue;

                if (!_tutorialLookup.TryGetValue(nextId, out var data) || data == null) continue;

                if (!PlayerGameSettings.ShouldDisplayTutorial(data.type)) continue;

                if (ShowPopup(data))
                {
                    return;
                }
            }
        }

        private bool ShowPopup(TutorialPopUpData data)
        {
            if (popupPrefab == null)
            {
                Debug.LogError("[TutorialPopupManager] popupPrefab is not assigned!");
                return false;
            }

            Canvas canvas = FindScreenSpaceCanvas();
            if (canvas == null)
            {
                Debug.LogError("[TutorialPopupManager] No Screen-Space Canvas found in the scene!");
                return false;
            }

            GameObject instance = Instantiate(popupPrefab, canvas.transform);
            RectTransform rt = instance.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            TutorialUIController controller = instance.GetComponent<TutorialUIController>()
                ?? instance.GetComponentInChildren<TutorialUIController>();

            if (controller == null)
            {
                Debug.LogError("[TutorialPopupManager] popupPrefab does not contain a TutorialUIController component!");
                if (Application.isPlaying)
                    Destroy(instance);
                else
                    DestroyImmediate(instance);
                return false;
            }

            _activePopup = controller;

            _seenTutorialIds.Add(data.id);
            SaveManager.SaveProfile();

            controller.Setup(data, HandleActivePopupClosed);
            return true;
        }

        private void HandleActivePopupClosed()
        {
            _activePopup = null;
            TryShowNextPopup();
        }

        private static Canvas FindScreenSpaceCanvas()
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);

            foreach (var c in canvases)
            {
                if (c.name == "UICanvas" &&
                    (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera))
                {
                    return c;
                }
            }

            foreach (var c in canvases)
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera)
                {
                    return c;
                }
            }

            return null;
        }

        private int GetPartyCount()
        {
            if (RunSessionManager.CurrentParty != null && RunSessionManager.CurrentParty.Count > 0)
            {
                return RunSessionManager.CurrentParty.Count;
            }

            return _activeBattleSystem != null && _activeBattleSystem.PlayerTeam != null
                ? _activeBattleSystem.PlayerTeam.Count
                : 0;
        }

        // --- Run-level trigger handlers ---

        private void HandleExhaustionChanged()
        {
            int limit = RunSessionManager.ExhaustionLimit;
            if (limit > 0 && RunSessionManager.ExhaustionRound * 4 >= limit * 3)
            {
                RequestTutorial(TutorialIds.Exhaustion);
            }
        }

        private void HandleRoomComplete()
        {
            if (RunSessionManager.IsHealRoom(RunSessionManager.CurrentRoomData))
            {
                RequestTutorial(TutorialIds.SustainYourParty);
            }

            if (_pendingVictoryPartyCount.HasValue)
            {
                int partyCount = _pendingVictoryPartyCount.Value;
                _pendingVictoryPartyCount = null;

                if (partyCount == 2)
                {
                    RequestTutorial(TutorialIds.PartyManagement);
                }
                else if (partyCount == 4)
                {
                    RequestTutorial(TutorialIds.ScrapRooms);
                }
            }
        }

        private void HandleMarionetteSelectionOpened()
        {
            RequestTutorial(TutorialIds.FocusOnDamage);

            if (SaveManager.GetRunCount() >= 2)
            {
                RequestTutorial(TutorialIds.StrongSynergies);
            }
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            UnsubscribeFromBattle();
            _activePopup = null;
            _pendingVictoryPartyCount = null;
            _pendingQueue.Clear();
            _queuedIds.Clear();
        }

        // --- Combat-level trigger handlers ---

        private void HandleBattleStarted()
        {
            if (_activeBattleSystem != null)
            {
                SubscribeAnimationQueue(_activeBattleSystem.animationQueue);
                SubscribeBattleTeams(_activeBattleSystem);
            }

            _pendingVictoryPartyCount = null;

            RequestTutorial(TutorialIds.Combat);

            if (GetPartyCount() == 2)
            {
                RequestTutorial(TutorialIds.Formation);
            }

            var combatConfig = GameDatabase.Instance != null ? GameDatabase.Instance.CombatConfig : null;
            if (combatConfig != null)
            {
                int midGameStart = combatConfig.GetStartRoomForTier(EnemyEncounterTier.MidGame);
                if (RunSessionManager.RoomProgression >= midGameStart + 2)
                {
                    RequestTutorial(TutorialIds.HighThreatTargets);
                }
            }
        }

        private void HandleBattleEnded(BattleOutcome outcome)
        {
            if (outcome == BattleOutcome.Victory)
            {
                _pendingVictoryPartyCount = GetPartyCount();
                TryShowNextPopup();
            }
            else
            {
                _pendingVictoryPartyCount = null;
                _pendingQueue.Clear();
                _queuedIds.Clear();
            }
        }

        private void HandleCharacterSpawned(CombatCharacter character)
        {
            SubscribeCharacter(character);
        }

        private void HandleWaitingForPlayerInput()
        {
            TryShowNextPopup();
        }

        private void HandleInputLockChanged(AnimationQueueState state)
        {
            if (!state.isInputLocked)
            {
                TryShowNextPopup();
            }
        }

        private void HandleCharacterDamageTaken(CombatCharacter character, int amount)
        {
            if (character == null || character.CharacterId != "ceci") return;

            int maxHP = character.GetEffectiveStats().maxHP;
            if (maxHP > 0 && character.currentHP > 0 && character.currentHP * 2 <= maxHP)
            {
                RequestTutorial(TutorialIds.ProtectCecilia);
            }
        }

        private bool HasAliveEnemy()
        {
            if (_activeBattleSystem == null || _activeBattleSystem.EnemyTeam == null)
                return false;

            foreach (var enemy in _activeBattleSystem.EnemyTeam)
            {
                if (enemy != null && enemy.IsAlive)
                    return true;
            }

            return false;
        }

        private void HandleCharacterStateChanged(CombatCharacter character, LifeState newState)
        {
            if (newState == LifeState.Pile && HasAliveEnemy())
            {
                RequestTutorial(TutorialIds.Piles);
            }
        }

        private void HandleCharacterStatusApplied(CombatCharacter target, StatusType type, bool succeeded, StatTarget? targetStat)
        {
            if (succeeded)
            {
                RequestTutorial(TutorialIds.StatusEffects);
            }
        }
    }
}

