using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Nevergreen.Combat;
using Nevergreen.Data;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class PartyMemberStatCalculatorTests
    {
        private List<Object> _objectsToCleanUp;

        [SetUp]
        public void SetUp()
        {
            _objectsToCleanUp = new List<Object>();
            GameDatabase.SetInstanceForTesting(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameDatabase.SetInstanceForTesting(null);
            if (_objectsToCleanUp != null)
            {
                foreach (var obj in _objectsToCleanUp)
                {
                    if (obj != null && !UnityEditor.EditorUtility.IsPersistent(obj))
                    {
                        Object.DestroyImmediate(obj);
                    }
                }
                _objectsToCleanUp.Clear();
            }
        }

        private PartyMemberInfo CreatePartyMember(int baseMaxHP = 100)
        {
            var charData = ScriptableObject.CreateInstance<CharacterData>();
            charData.characterId = "doll_test";
            charData.displayName = "Test Doll";

            var statBlock = ScriptableObject.CreateInstance<StatBlockData>();
            statBlock.maxHP = baseMaxHP;
            statBlock.attack = 20;
            statBlock.defense = 10;
            statBlock.accuracy = 90;
            statBlock.dodge = 15;
            statBlock.critChance = 8;
            statBlock.speed = 6;
            statBlock.bleedResist = 25;
            statBlock.blightResist = 30;
            statBlock.stunResist = 35;
            statBlock.debuffResist = 40;
            statBlock.moveResist = 45;
            _objectsToCleanUp.Add(statBlock);
            charData.statPerLevel.Add(statBlock);
            _objectsToCleanUp.Add(charData);

            return new PartyMemberInfo
            {
                character = charData,
                currentLevel = 1,
                perfections = new List<TraitData>(),
                imperfections = new List<TraitData>(),
                equippedTrinkets = new List<TrinketData>()
            };
        }

        private TraitData CreateStatTrait(string id, TraitType type, StatTarget target, AmplitudeType ampType, int amount)
        {
            var trait = ScriptableObject.CreateInstance<TraitData>();
            trait.traitId = id;
            trait.displayName = id;
            trait.traitType = type;
            trait.effectStrategies = new List<TraitEffectStrategy>
            {
                new StatModifierTraitStrategy
                {
                    targetStat = target,
                    amplitudeType = ampType,
                    amount = amount
                }
            };
            _objectsToCleanUp.Add(trait);
            return trait;
        }

        private TrinketData CreateStatTrinket(string id, StatTarget target, AmplitudeType ampType, float amount)
        {
            var trinket = ScriptableObject.CreateInstance<TrinketData>();
            trinket.trinketId = id;
            trinket.displayName = id;
            trinket.effectStrategies = new List<TrinketEffectStrategy>
            {
                new StatModifierTrinketStrategy
                {
                    statTarget = target,
                    amplitudeType = ampType,
                    amount = amount
                }
            };
            _objectsToCleanUp.Add(trinket);
            return trinket;
        }

        [Test]
        public void GetEffectiveMaxHP_WithNoTraitsOrTrinkets_ReturnsBaseMaxHP()
        {
            var member = CreatePartyMember(120);

            int maxHP = PartyMemberStatCalculator.GetEffectiveMaxHP(member);

            Assert.AreEqual(120, maxHP);
        }

        [Test]
        public void GetEffectiveMaxHP_AppliesFlatAndPercentageModifiersFromTraitsAndTrinkets()
        {
            // Base = 100
            // Flat: +20 (Perfection)
            // Percent: +25% (Perfection) - 10% (Imperfection) + 10% (Trinket) = +25%
            // Formula: (100 + 20) * (1 + 0.25) = 120 * 1.25 = 150
            var member = CreatePartyMember(100);
            member.perfections.Add(CreateStatTrait("P_Flat", TraitType.Perfection, StatTarget.MaxHP, AmplitudeType.Flat, 20));
            member.perfections.Add(CreateStatTrait("P_Pct", TraitType.Perfection, StatTarget.MaxHP, AmplitudeType.Percentage, 25));
            member.imperfections.Add(CreateStatTrait("I_Pct", TraitType.Imperfection, StatTarget.MaxHP, AmplitudeType.Percentage, -10));
            member.equippedTrinkets.Add(CreateStatTrinket("T_Pct", StatTarget.MaxHP, AmplitudeType.Percentage, 10f));

            int maxHP = PartyMemberStatCalculator.GetEffectiveMaxHP(member);

            Assert.AreEqual(150, maxHP);
        }

        [Test]
        public void GetEffectiveMaxHP_ClampsMinimumAtOne()
        {
            var member = CreatePartyMember(50);
            member.imperfections.Add(CreateStatTrait("I_HugeNeg", TraitType.Imperfection, StatTarget.MaxHP, AmplitudeType.Flat, -200));

            int maxHP = PartyMemberStatCalculator.GetEffectiveMaxHP(member);

            Assert.AreEqual(1, maxHP);
        }

        [Test]
        public void GetEffectiveMaxHP_SafelyIgnoresCombatOnlyStrategiesRequiringOwner()
        {
            var member = CreatePartyMember(100);

            var conditionalTrait = ScriptableObject.CreateInstance<TraitData>();
            conditionalTrait.traitId = "P_Cond";
            conditionalTrait.traitType = TraitType.Perfection;
            conditionalTrait.effectStrategies = new List<TraitEffectStrategy>
            {
                new LowHpStatModifierTraitStrategy
                {
                    targetStat = StatTarget.MaxHP,
                    amplitudeType = AmplitudeType.Percentage,
                    amount = 50
                },
                new RankStatModifierTraitStrategy
                {
                    targetStat = StatTarget.MaxHP,
                    amplitudeType = AmplitudeType.Flat,
                    amount = 50,
                    requiredRank = 1
                }
            };
            _objectsToCleanUp.Add(conditionalTrait);
            member.perfections.Add(conditionalTrait);

            int maxHP = PartyMemberStatCalculator.GetEffectiveMaxHP(member);

            Assert.AreEqual(100, maxHP);
        }

        [Test]
        public void GetEffectiveStats_WithNoModifiers_MatchesBaseStatBlockAll12Stats()
        {
            var member = CreatePartyMember(110);
            var raw = member.character.GetStatsForLevel(1);

            var eff = PartyMemberStatCalculator.GetEffectiveStats(member);

            Assert.IsNotNull(eff);
            Assert.AreEqual(raw.maxHP, eff.maxHP);
            Assert.AreEqual(raw.attack, eff.attack);
            Assert.AreEqual(raw.defense, eff.defense);
            Assert.AreEqual(raw.accuracy, eff.accuracy);
            Assert.AreEqual(raw.dodge, eff.dodge);
            Assert.AreEqual(raw.critChance, eff.critChance);
            Assert.AreEqual(raw.speed, eff.speed);
            Assert.AreEqual(raw.bleedResist, eff.bleedResist);
            Assert.AreEqual(raw.blightResist, eff.blightResist);
            Assert.AreEqual(raw.stunResist, eff.stunResist);
            Assert.AreEqual(raw.debuffResist, eff.debuffResist);
            Assert.AreEqual(raw.moveResist, eff.moveResist);
        }

        [Test]
        public void GetEffectiveStats_AppliesFlatAndPercentTraitsAndTrinketsAcrossAllStats()
        {
            var member = CreatePartyMember(100);
            // Attack: base 20, +10 flat, +50% => (20 + 10) * 1.5 = 45
            member.perfections.Add(CreateStatTrait("P_AtkFlat", TraitType.Perfection, StatTarget.Attack, AmplitudeType.Flat, 10));
            member.equippedTrinkets.Add(CreateStatTrinket("T_AtkPct", StatTarget.Attack, AmplitudeType.Percentage, 50f));
            // Speed: base 6, -2 flat => 4
            member.imperfections.Add(CreateStatTrait("I_SpdFlat", TraitType.Imperfection, StatTarget.Speed, AmplitudeType.Flat, -2));
            // BleedResist: base 25, Default (+15 is flat for resistances) => 40
            member.perfections.Add(CreateStatTrait("P_Bleed", TraitType.Perfection, StatTarget.BleedResist, AmplitudeType.Default, 15));
            // CritChance: base 8, Default (+7 is flat for CritChance) => 15
            member.equippedTrinkets.Add(CreateStatTrinket("T_Crit", StatTarget.CritChance, AmplitudeType.Default, 7f));

            var eff = PartyMemberStatCalculator.GetEffectiveStats(member);

            Assert.AreEqual(45, eff.attack);
            Assert.AreEqual(4, eff.speed);
            Assert.AreEqual(40, eff.bleedResist);
            Assert.AreEqual(15, eff.critChance);
            // Raw stat block remains untouched
            Assert.AreEqual(20, member.character.GetStatsForLevel(1).attack);
        }

        [Test]
        public void GetEffectiveStats_ClampsFloorAtZeroForCoreAndResistances_AndOneForMaxHP()
        {
            var member = CreatePartyMember(50);
            member.imperfections.Add(CreateStatTrait("I_HP", TraitType.Imperfection, StatTarget.MaxHP, AmplitudeType.Flat, -500));
            member.imperfections.Add(CreateStatTrait("I_Atk", TraitType.Imperfection, StatTarget.Attack, AmplitudeType.Flat, -500));
            member.imperfections.Add(CreateStatTrait("I_Stun", TraitType.Imperfection, StatTarget.StunResist, AmplitudeType.Flat, -500));

            var eff = PartyMemberStatCalculator.GetEffectiveStats(member);

            Assert.AreEqual(1, eff.maxHP);
            Assert.AreEqual(0, eff.attack);
            Assert.AreEqual(0, eff.stunResist);
        }

        [Test]
        public void GetEffectiveStats_EnforcesDefenseAndDodgeCapsFromCombatConfig()
        {
            var member = CreatePartyMember(100);
            member.perfections.Add(CreateStatTrait("P_Def", TraitType.Perfection, StatTarget.Defense, AmplitudeType.Flat, 200));
            member.equippedTrinkets.Add(CreateStatTrinket("T_Dod", StatTarget.Dodge, AmplitudeType.Flat, 200f));

            var explicitCfg = ScriptableObject.CreateInstance<CombatConfig>();
            explicitCfg.defenseCap = 80;
            explicitCfg.dodgeCap = 75;
            _objectsToCleanUp.Add(explicitCfg);

            var effExplicit = PartyMemberStatCalculator.GetEffectiveStats(member, explicitCfg);
            Assert.AreEqual(80, effExplicit.defense);
            Assert.AreEqual(75, effExplicit.dodge);

            var dbCfg = ScriptableObject.CreateInstance<CombatConfig>();
            dbCfg.defenseCap = 90;
            dbCfg.dodgeCap = 85;
            _objectsToCleanUp.Add(dbCfg);
            var db = GameDatabase.CreateForTesting(combatCfg: dbCfg);
            _objectsToCleanUp.Add(db);
            GameDatabase.SetInstanceForTesting(db);

            var effFromDb = PartyMemberStatCalculator.GetEffectiveStats(member);
            Assert.AreEqual(90, effFromDb.defense);
            Assert.AreEqual(85, effFromDb.dodge);
        }

        [Test]
        public void GetEffectiveStats_NullMemberOrMissingStatBlock_ReturnsNull()
        {
            Assert.IsNull(PartyMemberStatCalculator.GetEffectiveStats(null));
            Assert.IsNull(PartyMemberStatCalculator.GetEffectiveStats(new PartyMemberInfo()));

            var emptyChar = ScriptableObject.CreateInstance<CharacterData>();
            emptyChar.displayName = "EmptyChar";
            _objectsToCleanUp.Add(emptyChar);

            LogAssert.Expect(LogType.Error, "[CharacterData] 'EmptyChar' has no stat entries.");
            Assert.IsNull(PartyMemberStatCalculator.GetEffectiveStats(new PartyMemberInfo { character = emptyChar }));
        }

        [Test]
        public void GetEffectiveStats_IncludesFirstRoundStrategyOutsideCombat()
        {
            var member = CreatePartyMember(100);
            var firstRoundTrait = ScriptableObject.CreateInstance<TraitData>();
            firstRoundTrait.traitId = "P_FirstRound";
            firstRoundTrait.traitType = TraitType.Perfection;
            firstRoundTrait.effectStrategies = new List<TraitEffectStrategy>
            {
                new FirstRoundStatModifierTraitStrategy
                {
                    targetStat = StatTarget.Speed,
                    amplitudeType = AmplitudeType.Flat,
                    amount = 5
                }
            };
            _objectsToCleanUp.Add(firstRoundTrait);
            member.perfections.Add(firstRoundTrait);

            var eff = PartyMemberStatCalculator.GetEffectiveStats(member);

            Assert.AreEqual(11, eff.speed); // 6 + 5
        }

        [Test]
        public void GetEffectiveStats_MatchesCombatCharacterGetEffectiveStats_WithIdenticalTraitsAndTrinkets()
        {
            var cfg = ScriptableObject.CreateInstance<CombatConfig>();
            cfg.defenseCap = 95;
            cfg.dodgeCap = 95;
            _objectsToCleanUp.Add(cfg);

            var member = CreatePartyMember(100);
            member.perfections.Add(CreateStatTrait("P1", TraitType.Perfection, StatTarget.MaxHP, AmplitudeType.Percentage, 20));
            member.perfections.Add(CreateStatTrait("P2", TraitType.Perfection, StatTarget.Attack, AmplitudeType.Flat, 5));
            member.imperfections.Add(CreateStatTrait("I1", TraitType.Imperfection, StatTarget.Dodge, AmplitudeType.Flat, -3));
            member.equippedTrinkets.Add(CreateStatTrinket("T1", StatTarget.Defense, AmplitudeType.Flat, 150f));

            var go = new GameObject("CombatChar");
            _objectsToCleanUp.Add(go);
            var cc = go.AddComponent<CombatCharacter>();
            cc.characterData = member.character;
            cc.partyInfo = member;
            cc.combatConfig = cfg;
            cc.InitializeForCombat(Team.Player, 1);

            var outOfCombat = PartyMemberStatCalculator.GetEffectiveStats(member, cfg);
            var inCombat = cc.GetEffectiveStats();

            Assert.AreEqual(inCombat.maxHP, outOfCombat.maxHP);
            Assert.AreEqual(inCombat.attack, outOfCombat.attack);
            Assert.AreEqual(inCombat.defense, outOfCombat.defense);
            Assert.AreEqual(inCombat.accuracy, outOfCombat.accuracy);
            Assert.AreEqual(inCombat.dodge, outOfCombat.dodge);
            Assert.AreEqual(inCombat.critChance, outOfCombat.critChance);
            Assert.AreEqual(inCombat.speed, outOfCombat.speed);
            Assert.AreEqual(inCombat.bleedResist, outOfCombat.bleedResist);
            Assert.AreEqual(inCombat.blightResist, outOfCombat.blightResist);
            Assert.AreEqual(inCombat.stunResist, outOfCombat.stunResist);
            Assert.AreEqual(inCombat.debuffResist, outOfCombat.debuffResist);
            Assert.AreEqual(inCombat.moveResist, outOfCombat.moveResist);
        }

        [Test]
        public void CombatCharacter_Initialize_FullHPNull_SpawnsAtEffectiveMaxHP()
        {
            var member = CreatePartyMember(100);
            member.currentHP = null; // Full HP
            member.perfections.Add(CreateStatTrait("P_HP", TraitType.Perfection, StatTarget.MaxHP, AmplitudeType.Percentage, 20));
            member.equippedTrinkets.Add(CreateStatTrinket("T_HP", StatTarget.MaxHP, AmplitudeType.Flat, 10f));
            // Effective MaxHP = (100 + 10) * 1.2 = 132

            var go = new GameObject("CombatCharFullHP");
            _objectsToCleanUp.Add(go);
            var cc = go.AddComponent<CombatCharacter>();
            cc.characterData = member.character;
            cc.partyInfo = member;
            cc.InitializeForCombat(Team.Player, 1);

            Assert.AreEqual(132, cc.GetEffectiveStats().maxHP);
            Assert.AreEqual(132, cc.currentHP, "Full-HP marionette should initialize at effective MaxHP, not base MaxHP.");
            Assert.AreEqual(132, member.currentHP);
        }

        [Test]
        public void ClampCurrentHP_ClampsWhenTrinketOrTraitReducesEffectiveMaxHP()
        {
            var globalCfg = ScriptableObject.CreateInstance<GlobalConfig>();
            globalCfg.maxPerfections = 3;
            globalCfg.maxImperfections = 3;
            _objectsToCleanUp.Add(globalCfg);
            var db = GameDatabase.CreateForTesting(globalCfg: globalCfg);
            _objectsToCleanUp.Add(db);
            GameDatabase.SetInstanceForTesting(db);

            var member = CreatePartyMember(100);
            var plusHpTrinket = CreateStatTrinket("T_Plus20", StatTarget.MaxHP, AmplitudeType.Flat, 20f);
            Assert.IsTrue(member.TryEquipTrinket(plusHpTrinket));
            member.currentHP = 115; // Below 120 effective max, above 100 base max

            // Unequipping +20 MaxHP drops effective max from 120 -> 100; 115 >= 100 clamps to null (full health)
            Assert.IsTrue(member.TryUnequipTrinket(plusHpTrinket));
            Assert.IsNull(member.currentHP, "Unequipping +MaxHP trinket should clamp currentHP >= new effectiveMaxHP to null.");

            // Adding a -30 MaxHP imperfection while at 80/100 drops effective max to 70; 80 >= 70 clamps to null
            member.currentHP = 80;
            var minusHpImperf = CreateStatTrait("I_Minus30", TraitType.Imperfection, StatTarget.MaxHP, AmplitudeType.Flat, -30);
            Assert.IsTrue(member.TryAddTrait(minusHpImperf));
            Assert.IsNull(member.currentHP, "Adding -MaxHP imperfection should clamp currentHP >= new effectiveMaxHP to null.");
        }
    }
}
