using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Tracks the lifecycle state of a combat entity.
    /// </summary>
    public enum LifeState
    {
        Alive,      // Active participant, takes turns.
        Dying,      // Intermediate state during death animation.
        Pile,       // Spatial anchor, 50% HP, no turns, decay-based.
        Destroyed,  // Removed from formation/logic.
        Downed      // 0 HP, still targetable for AOE, revives at round end if others live.
    }

    /// <summary>
    /// Runtime combat entity. Attached to each character prefab in the combat scene.
    /// Holds current HP, resolved stats, rank, skills, and active status effects.
    /// </summary>
    public class CombatCharacter : MonoBehaviour
    {
        [Header("Character Setup")]
        [Tooltip("Character definition data asset.")]
        public CharacterData characterData;

        public string TakeDamageStateName => (characterData != null && characterData.takeDamageClip != null) 
            ? characterData.takeDamageClip.name 
            : "TakeDamage";

        public float TakeDamageClipDuration => (characterData != null && characterData.takeDamageClip != null && characterData.takeDamageClip.length > 0f)
            ? characterData.takeDamageClip.length 
            : 0.5f;

        public string MoveForwardStateName => (characterData != null && characterData.moveForwardClip != null)
            ? characterData.moveForwardClip.name
            : null;

        public float MoveForwardClipDuration => (characterData != null && characterData.moveForwardClip != null && characterData.moveForwardClip.length > 0f)
            ? characterData.moveForwardClip.length
            : 0.5f;

        public string MoveBackwardStateName => (characterData != null && characterData.moveBackwardClip != null)
            ? characterData.moveBackwardClip.name
            : null;

        public float MoveBackwardClipDuration => (characterData != null && characterData.moveBackwardClip != null && characterData.moveBackwardClip.length > 0f)
            ? characterData.moveBackwardClip.length
            : 0.5f;

        [Tooltip("Current level of this character.")]
        [Min(1)]
        public int currentLevel = 1;

        // --- Runtime State (set during combat setup) ---
        public int currentHP
        {
            get => _currentHP;
            set
            {
                if (_currentHP != value)
                {
                    _currentHP = value;
                    if (team == Team.Player)
                    {
                        var partyInfo = RunSessionManager.CurrentParty?.Find(p => p.character == this.characterData);
                        if (partyInfo != null)
                        {
                            partyInfo.currentHP = _currentHP;
                        }
                    }
                }
            }
        }
        [SerializeField]private int _currentHP;

        [HideInInspector] public int rank;
        [HideInInspector] 
        public LifeState state 
        { 
            get => _state; 
            set 
            {
                if (_state != value)
                {
                    _state = value;
                    if (_state == LifeState.Destroyed || _state == LifeState.Dying)
                    {
                        if (team == Team.Player)
                        {
                            var partyInfo = RunSessionManager.CurrentParty?.Find(p => p.character == this.characterData);
                            if (partyInfo != null)
                            {
                                partyInfo.currentHP = 0;
                            }
                        }
                    }
                    OnStateChanged?.Invoke(this, _state);
                }
            }
        }
        private LifeState _state = LifeState.Alive;
        [HideInInspector] public int pileDuration; // Turns remaining before Pile decays
        [HideInInspector] public Team team;
        [HideInInspector] public CombatConfig combatConfig;
        [HideInInspector] public CombatStats baseStats;
        [HideInInspector] public List<SkillData> equippedSkills = new List<SkillData>();
        [HideInInspector] public List<StatusEffectInstance> statusEffects = new List<StatusEffectInstance>();
        [HideInInspector] public List<TraitInstance> activeTraits = new List<TraitInstance>();
        [HideInInspector] public List<TrinketInstance> activeTrinkets = new List<TrinketInstance>();

        /// <summary>
        /// Optional injectable reference to the PartyMemberInfo for this character.
        /// If set, takes priority over RunSessionManager lookup during initialization.
        /// </summary>
        [HideInInspector] public PartyMemberInfo partyInfo;

        [HideInInspector] public bool isStunned = false;
        [HideInInspector] public int skillUsesThisBattle_count = 0;

        public Animator animator { get; private set; }

        // Track per-skill uses this battle (skill id -> uses)
        private Dictionary<string, int> _skillUseTracker = new Dictionary<string, int>();

        public string DisplayName => characterData != null && !string.IsNullOrEmpty(characterData.displayName) ? characterData.displayName : gameObject.name;
        public string CharacterId => characterData != null ? characterData.characterId : "";
        public bool IsAlive => state == LifeState.Alive;
        public bool IsPile => state == LifeState.Pile;
        public bool IsDowned => state == LifeState.Downed;
        public bool IsPlayerTeam => team == Team.Player;
        public bool IsStealthed => statusEffects.Any(s => s.type == StatusType.Stealth && !s.IsExpired);

        /// <summary>
        /// Returns all ranks this character currently occupies, based on anchor rank and size.
        /// A size-1 character at rank 2 returns [2]. A size-2 character at rank 1 returns [1, 2].
        /// </summary>
        public List<int> OccupiedRanks
        {
            get
            {
                int charSize = (characterData != null) ? characterData.size : 1;
                var ranks = new List<int>(charSize);
                for (int i = 0; i < charSize; i++)
                    ranks.Add(rank + i);
                return ranks;
            }
        }

        // --- Events ---
        public event Action<CombatCharacter, int> OnDamageTaken; // character, amount
        public event Action<CombatCharacter, int> OnHealed;      // character, amount
        public event Action<CombatCharacter, StatusType, bool, StatTarget?> OnStatusApplied;
        public event Action<CombatCharacter, StatusType, int> OnPeriodicEffectApplied;
        public event Action<CombatCharacter, bool> OnDefeated; // character, wasCritical
        public event Action<CombatCharacter> OnStatsChanged;
        public event Action<CombatCharacter, LifeState> OnStateChanged;

        /// <summary>
        /// Initialize this character for combat from its CharacterData.
        /// Called by BattleSystem during combat setup.
        /// </summary>
        public void InitializeForCombat(Team assignedTeam, int assignedRank)
        {
            if (characterData == null)
            {
                Debug.LogError($"[CombatCharacter] No CharacterData assigned to {gameObject.name}");
                return;
            }

            team = assignedTeam;
            rank = assignedRank;


            // Resolve stats from level
            var resolvedPartyInfo = partyInfo ?? RunSessionManager.CurrentParty?.Find(p => p.character == this.characterData);
            if (team == Team.Player && resolvedPartyInfo != null)
            {
                partyInfo = resolvedPartyInfo;
                currentLevel = resolvedPartyInfo.currentLevel;
            }

            StatBlockData statBlock = characterData.GetStatsForLevel(currentLevel);
            if (statBlock == null) return;

            baseStats = new CombatStats(statBlock);

            bool startAtFullHP = !(team == Team.Player && resolvedPartyInfo != null && resolvedPartyInfo.currentHP.HasValue);
            if (!startAtFullHP)
            {
                currentHP = resolvedPartyInfo.currentHP.Value;
            }
            else
            {
                currentHP = baseStats.maxHP;
            }

            // Equip skills: check RunSessionManager for player-selected skills, fallback to defaults
            equippedSkills.Clear();

            if (team == Team.Player && resolvedPartyInfo != null && resolvedPartyInfo.equippedSkills != null && resolvedPartyInfo.equippedSkills.Count > 0)
            {
                equippedSkills.AddRange(resolvedPartyInfo.equippedSkills);
            }
            else
            {
                // Fallback to the default CharacterData.availableSkills
                int count = Mathf.Min(4, characterData.availableSkills.Count);
                for (int i = 0; i < count; i++)
                {
                    if (characterData.availableSkills[i] != null)
                        equippedSkills.Add(characterData.availableSkills[i]);
                }
            }

            if (team == Team.Enemy)
            {
                var brain = GetComponent<Nevergreen.Combat.AI.AIBrain>();
                if (brain == null)
                {
                    brain = gameObject.AddComponent<Nevergreen.Combat.AI.AIBrain>();
                }
                brain.profile = characterData.defaultAIProfile;
            }

            // Reset status tracking
            statusEffects.Clear();
            _skillUseTracker.Clear();
            isStunned = false;
            state = LifeState.Alive;

            // Apply On-Spawn Status Effects
            var spawnEffects = GetComponents<StatusEffectOnSpawn>();
            foreach (var effect in spawnEffects)
            {
                effect.ApplyTo(this);
            }

            // Activate traits from PartyMemberInfo
            DeactivateAllTraits();
            DeactivateAllTrinkets();
            if (team == Team.Player && resolvedPartyInfo != null)
            {
                foreach (var traitData in resolvedPartyInfo.perfections)
                {
                    if (traitData != null)
                    {
                        var instance = new TraitInstance(traitData, this, null);
                        activeTraits.Add(instance);
                    }
                }
                foreach (var traitData in resolvedPartyInfo.imperfections)
                {
                    if (traitData != null)
                    {
                        var instance = new TraitInstance(traitData, this, null);
                        activeTraits.Add(instance);
                    }
                }
                foreach (var trinketData in resolvedPartyInfo.equippedTrinkets)
                {
                    if (trinketData != null)
                    {
                        var instance = new TrinketInstance(trinketData, this, null);
                        activeTrinkets.Add(instance);
                    }
                }
            }

            if (startAtFullHP)
            {
                currentHP = GetEffectiveStats().maxHP;
                if (team == Team.Player && resolvedPartyInfo != null)
                {
                    resolvedPartyInfo.currentHP = currentHP;
                }
            }
            else
            {
                ClampCurrentHPToEffectiveMax();
            }

            animator = GetComponentInChildren<Animator>();
            if (animator == null)
            {
                Debug.LogWarning($"[CombatCharacter] {DisplayName} - No Animator found in children! Animations will be skipped.");
            }
        }

        /// <summary>
        /// Get effective stats after applying all active buff/debuff status effects.
        /// </summary>
        public CombatStats GetEffectiveStats()
        {
            if (baseStats == null) return new CombatStats();

            // --- Phase 0: Collect passive trait modifiers ---
            var traitMod = new TraitStatModifier();
            foreach (var trait in activeTraits)
            {
                trait.ModifyStats(traitMod);
            }
            foreach (var trinket in activeTrinkets)
            {
                trinket.ModifyStats(traitMod);
            }

            // Track accumulated percentage and flat modifiers for every stat target
            var netPercent = new Dictionary<StatTarget, float>();
            var netFlat = new Dictionary<StatTarget, int>();

            foreach (var status in statusEffects)
            {
                if (status.IsExpired) continue;

                if (status.type == StatusType.Flight)
                {
                    if (!netFlat.ContainsKey(StatTarget.Dodge)) netFlat[StatTarget.Dodge] = 0;
                    netFlat[StatTarget.Dodge] += status.amplitude;
                    continue;
                }

                float sign = (status.type == StatusType.Buff) ? 1f : (status.type == StatusType.Debuff) ? -1f : 0f;
                if (sign == 0f) continue;

                // 1. Resolve calculation type dynamically
                var resolvedType = status.amplitudeType;
                if (resolvedType == AmplitudeType.Default)
                {
                    resolvedType = IsFlatStat(status.targetStat) ? AmplitudeType.Flat : AmplitudeType.Percentage;
                }

                // 2. Accumulate in the corresponding dictionary
                if (resolvedType == AmplitudeType.Flat)
                {
                    if (!netFlat.ContainsKey(status.targetStat)) netFlat[status.targetStat] = 0;
                    netFlat[status.targetStat] += Mathf.RoundToInt(sign * status.amplitude);
                }
                else // AmplitudeType.Percentage
                {
                    if (!netPercent.ContainsKey(status.targetStat)) netPercent[status.targetStat] = 0f;
                    netPercent[status.targetStat] += sign * (status.amplitude / 100f);
                }
            }

            // Merge trait modifiers into the accumulator dictionaries
            foreach (var kvp in traitMod.flatBonuses)
            {
                if (!netFlat.ContainsKey(kvp.Key)) netFlat[kvp.Key] = 0;
                netFlat[kvp.Key] += kvp.Value;
            }
            foreach (var kvp in traitMod.percentBonuses)
            {
                if (!netPercent.ContainsKey(kvp.Key)) netPercent[kvp.Key] = 0f;
                netPercent[kvp.Key] += kvp.Value / 100f;
            }

            CombatStats effective = ApplyStatModifiers(baseStats, netPercent, netFlat, combatConfig);

            // Apply innate Pile bonuses
            if (state == LifeState.Pile)
            {
                effective.moveResist += 300;
            }

            return effective;
        }

        /// <summary>
        /// Applies flat and percentage stat modifiers across all 12 stats, enforces floor clamping,
        /// and applies upper caps for Defense and Dodge from <paramref name="combatConfig"/> when provided.
        /// </summary>
        public static CombatStats ApplyStatModifiers(
            CombatStats baseStats,
            Dictionary<StatTarget, float> netPercent,
            Dictionary<StatTarget, int> netFlat,
            CombatConfig combatConfig = null)
        {
            if (baseStats == null) return new CombatStats();

            netPercent ??= new Dictionary<StatTarget, float>();
            netFlat ??= new Dictionary<StatTarget, int>();

            CombatStats effective = baseStats.Clone();

            effective.attack = GetModifiedStatValue(baseStats.attack, StatTarget.Attack, netPercent, netFlat);
            effective.defense = GetModifiedStatValue(baseStats.defense, StatTarget.Defense, netPercent, netFlat);
            effective.accuracy = GetModifiedStatValue(baseStats.accuracy, StatTarget.Accuracy, netPercent, netFlat);
            effective.dodge = GetModifiedStatValue(baseStats.dodge, StatTarget.Dodge, netPercent, netFlat);
            effective.critChance = GetModifiedStatValue(baseStats.critChance, StatTarget.CritChance, netPercent, netFlat);
            effective.speed = GetModifiedStatValue(baseStats.speed, StatTarget.Speed, netPercent, netFlat);
            effective.maxHP = GetModifiedStatValue(baseStats.maxHP, StatTarget.MaxHP, netPercent, netFlat);

            effective.bleedResist = GetModifiedStatValue(baseStats.bleedResist, StatTarget.BleedResist, netPercent, netFlat);
            effective.blightResist = GetModifiedStatValue(baseStats.blightResist, StatTarget.BlightResist, netPercent, netFlat);
            effective.stunResist = GetModifiedStatValue(baseStats.stunResist, StatTarget.StunResist, netPercent, netFlat);
            effective.debuffResist = GetModifiedStatValue(baseStats.debuffResist, StatTarget.DebuffResist, netPercent, netFlat);
            effective.moveResist = GetModifiedStatValue(baseStats.moveResist, StatTarget.MoveResist, netPercent, netFlat);

            if (combatConfig != null)
            {
                effective.defense = Mathf.Min(effective.defense, combatConfig.defenseCap);
                effective.dodge = Mathf.Min(effective.dodge, combatConfig.dodgeCap);
            }

            return effective;
        }

        private bool IsFlatStat(StatTarget target)
        {
            return target == StatTarget.CritChance ||
                   target == StatTarget.BleedResist ||
                   target == StatTarget.BlightResist ||
                   target == StatTarget.StunResist ||
                   target == StatTarget.DebuffResist ||
                   target == StatTarget.MoveResist;
        }

        /// <summary>
        /// Centralized mathematical logic for stat modifiers.
        /// DESIGNER SPEC: Applies flat additions first, then scales by percentage multipliers.
        /// Formula: (Base + FlatMod) * (1.0 + PercentMod)
        /// Clamped: MaxHP is clamped at minimum 1; all other stats are clamped at minimum 0.
        /// </summary>
        public static int GetModifiedStatValue(int baseVal, StatTarget target, Dictionary<StatTarget, float> netPercent, Dictionary<StatTarget, int> netFlat)
        {
            float percentMod = netPercent.TryGetValue(target, out float p) ? p : 0f;
            int flatMod = netFlat.TryGetValue(target, out int f) ? f : 0;
            
            int raw = Mathf.RoundToInt((baseVal + flatMod) * (1f + percentMod));
            int minVal = (target == StatTarget.MaxHP) ? 1 : 0;
            return Mathf.Max(minVal, raw);
        }

        /// <summary>
        /// Apply damage to this character.
        /// </summary>
        public void TakeDamage(int amount, bool isCritical = false)
        {
            if (!IsAlive && !IsPile && !IsDowned) return;

            if (IsDowned) return;

            int actual = Mathf.Max(0, amount);
            currentHP = Mathf.Max(0, currentHP - actual);

            OnDamageTaken?.Invoke(this, actual);

            if (currentHP <= 0)
            {
                if (state == LifeState.Pile)
                {
                    state = LifeState.Destroyed;
                }
                else
                {
                    bool intercepted = false;
                    foreach (var status in statusEffects.ToList())
                    {
                        if (status.TryInterceptDefeat(isCritical))
                        {
                            intercepted = true;
                            break;
                        }
                    }

                    if (!intercepted)
                    {
                        state = LifeState.Dying;
                        OnDefeated?.Invoke(this, isCritical);
                    }
                }
            }
        }

        /// <summary>
        /// Heal this character. Blocked for the player team while the run is exhausted.
        /// </summary>
        /// <returns>The actual amount healed (never negative).</returns>
        public int Heal(int amount)
        {
            if (IsPlayerTeam && RunSessionManager.IsExhausted)
            {
                amount = 0;
            }

            return ApplyHeal(amount);
        }

        /// <summary>
        /// Applies healing clamped to [0, missing HP]. Bypasses the exhaustion gate.
        /// </summary>
        private int ApplyHeal(int amount)
        {
            if (!IsAlive && !IsDowned) return 0;

            int effMax = GetEffectiveStats().maxHP;
            int missing = Mathf.Max(0, effMax - currentHP);
            int actual = Mathf.Clamp(amount, 0, missing);
            currentHP += actual;

            OnHealed?.Invoke(this, actual);
            return actual;
        }

        public void EnterDownedState()
        {
            if (state == LifeState.Downed || state == LifeState.Dying || state == LifeState.Destroyed) return;
            state = LifeState.Downed;
            
            // Clear all other statuses
            var toRemove = statusEffects.Where(s => s.type != StatusType.LifeLink).ToList();
            foreach (var status in toRemove)
            {
                RemoveStatus(status);
            }
        }

        public void ReviveFromDowned(int hpToRestore)
        {
            if (state != LifeState.Downed) return;
            state = LifeState.Alive;
            ApplyHeal(hpToRestore);
        }

        public void ProcessDefeatFromDowned()
        {
            if (state != LifeState.Downed) return;
            
            state = LifeState.Dying;
            OnDefeated?.Invoke(this, false);
        }

        /// <summary>
        /// Checks whether the character currently has an active (non-expired) status effect of the specified type.
        /// </summary>
        public bool HasActiveStatus(StatusType type)
        {
            return statusEffects.Any(s => s.type == type && !s.IsExpired);
        }

        /// <summary>
        /// Add a status effect to this character.
        /// Returns true if the status was successfully added, or false if it was ignored (e.g. duplicate Stun).
        /// </summary>
        public bool AddStatus(StatusEffectInstance status)
        {
            if (status == null) return false;

            // Stun does not stack: if already stunned with an active stun, ignore subsequent applications completely
            if (status.type == StatusType.Stun && HasActiveStatus(StatusType.Stun))
            {
                return false;
            }

            statusEffects.Add(status);
            status.OnAdded(this);

            if (status.type == StatusType.Stun)
            {
                isStunned = true;
            }

            ClampCurrentHPToEffectiveMax();
            OnStatsChanged?.Invoke(this);
            return true;
        }

        public void RemoveStatus(StatusEffectInstance status)
        {
            if (statusEffects.Remove(status))
            {
                status.OnRemoved();
                
                // Re-check stun state if a stun was removed
                if (status.type == StatusType.Stun)
                {
                    isStunned = HasActiveStatus(StatusType.Stun);
                }
                
                TriggerStatsChanged();
            }
        }

        public void TriggerStatusApplied(StatusType type, bool succeeded, StatTarget? targetStat = null)
        {
            OnStatusApplied?.Invoke(this, type, succeeded, targetStat);
        }

        public void TriggerPeriodicEffectApplied(StatusType type, int amount)
        {
            OnPeriodicEffectApplied?.Invoke(this, type, amount);
        }

        public void TriggerStatsChanged()
        {
            ClampCurrentHPToEffectiveMax();
            OnStatsChanged?.Invoke(this);
        }

        public void ClampCurrentHPToEffectiveMax()
        {
            int effMax = GetEffectiveStats().maxHP;
            if (currentHP > effMax)
            {
                currentHP = effMax;
            }
        }

        /// <summary>
        /// Check if a skill can be used from any of this character's occupied ranks.
        /// </summary>
        public bool CanUseSkillFromRank(SkillData skill)
        {
            foreach (int r in OccupiedRanks)
            {
                if (skill.useRanks.Contains(r))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Check if a skill has remaining uses this battle.
        /// </summary>
        public bool HasRemainingUses(SkillData skill)
        {
            if (skill.maxUsesPerBattle < 0) return true; // unlimited
            _skillUseTracker.TryGetValue(skill.skillId, out int used);
            return used < skill.maxUsesPerBattle;
        }

        /// <summary>
        /// Record a use of a skill for per-battle tracking.
        /// </summary>
        public void RecordSkillUse(SkillData skill)
        {
            if (!_skillUseTracker.ContainsKey(skill.skillId))
                _skillUseTracker[skill.skillId] = 0;
            _skillUseTracker[skill.skillId]++;
        }

        /// <summary>
        /// Get the resistance value for a given status type.
        /// </summary>
        public int GetResistance(StatusType type)
        {
            CombatStats eff = GetEffectiveStats();
            return type switch
            {
                StatusType.Bleed => eff.bleedResist,
                StatusType.Blight => eff.blightResist,
                StatusType.Stun => eff.stunResist,
                StatusType.Debuff => eff.debuffResist,
                StatusType.HealReceivedReduction => eff.debuffResist,
                StatusType.Move => eff.moveResist,
                StatusType.Shuffle => eff.moveResist,
                _ => 0
            };
        }

        /// <summary>
        /// Deactivates and clears all active traits. Called during cleanup or re-initialization.
        /// </summary>
        public void DeactivateAllTraits()
        {
            foreach (var trait in activeTraits)
            {
                trait.Deactivate();
            }
            activeTraits.Clear();
        }

        /// <summary>
        /// Deactivates and clears all active trinkets. Called during cleanup or re-initialization.
        /// </summary>
        public void DeactivateAllTrinkets()
        {
            foreach (var trinket in activeTrinkets)
            {
                trinket.Deactivate();
            }
            activeTrinkets.Clear();
        }

        /// <summary>
        /// Activates all traits and trinkets (called after BattleSystem reference is available).
        /// </summary>
        public void ActivateTraits(BattleSystem battleSystem)
        {
            foreach (var trait in activeTraits)
            {
                trait.battleSystem = battleSystem;
                trait.Activate();
            }
            foreach (var trinket in activeTrinkets)
            {
                trinket.battleSystem = battleSystem;
                trinket.Activate();
            }
        }
    }

    public enum Team
    {
        Player,
        Enemy
    }
}
