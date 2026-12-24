using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nevergreen.Combat;
using Nevergreen.Data;
using Nevergreen.Prototype;

namespace Nevergreen.Tests
{
    [TestFixture]
    public class StatusIconTests
    {
        private CombatConfig config;
        private HPBar hpBar;
        private GameObject hpBarGO;
        private CombatCharacter character;
        private GameObject statusIconPrefab;
        private RectTransform statusIconContainer;

        [SetUp]
        public void Setup()
        {
            // Setup CombatConfig
            config = ScriptableObject.CreateInstance<CombatConfig>();
            config.statusIcons = new List<StatusIconMapping>();

            // Mock GameDatabase (since HPBar queries it)
            var gameDb = GameDatabase.CreateForTesting(combatCfg: config);
            GameDatabase.SetInstanceForTesting(gameDb);

            // Setup CombatCharacter
            var charGo = new GameObject("TestCharacter");
            character = charGo.AddComponent<CombatCharacter>();
            character.baseStats = new CombatStats { maxHP = 100 };
            character.currentHP = 100;

            // Setup HPBar components
            hpBarGO = new GameObject("HPBar");
            hpBar = hpBarGO.AddComponent<HPBar>();
            
            var containerGO = new GameObject("Container");
            statusIconContainer = containerGO.AddComponent<RectTransform>();
            statusIconContainer.SetParent(hpBarGO.transform, false);

            var iconGO = new GameObject("IconPrefab");
            iconGO.AddComponent<Image>();
            statusIconPrefab = iconGO;

            hpBar.statusIconContainer = statusIconContainer;
            hpBar.statusIconPrefab = statusIconPrefab;
        }

        [TearDown]
        public void Teardown()
        {
            var db = GameDatabase.Instance;
            GameDatabase.SetInstanceForTesting(null);
            if (db != null) Object.DestroyImmediate(db);
            
            Object.DestroyImmediate(hpBarGO);
            Object.DestroyImmediate(character.gameObject);
            Object.DestroyImmediate(statusIconPrefab);
            Object.DestroyImmediate(config);

            var type = typeof(Nevergreen.UI.TooltipEvents);
            type.GetField("OnShowStatusTooltip", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.SetValue(null, null);
            type.GetField("OnHideStatusTooltip", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.SetValue(null, null);
        }

        [Test]
        public void CombatConfig_GetStatusIcon_ResolvesCorrectly()
        {
            var genericSprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            var specificSprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);

            config.statusIcons.Add(new StatusIconMapping
            {
                statusType = StatusType.Buff,
                specifyStatTarget = false,
                icon = genericSprite
            });

            config.statusIcons.Add(new StatusIconMapping
            {
                statusType = StatusType.Buff,
                specifyStatTarget = true,
                targetStat = StatTarget.Speed,
                icon = specificSprite
            });

            // Specific match (Buff on Speed)
            Assert.AreEqual(specificSprite, config.GetStatusIcon(StatusType.Buff, StatTarget.Speed));

            // Generic fallback (Buff on Attack)
            Assert.AreEqual(genericSprite, config.GetStatusIcon(StatusType.Buff, StatTarget.Attack));

            // No match
            Assert.IsNull(config.GetStatusIcon(StatusType.Bleed, StatTarget.Attack));
        }

        [Test]
        public void HPBar_Refresh_GroupsDifferentBuffStatsIntoSingleIcon()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Buff, icon = sprite });
            statusIconPrefab.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            hpBar.Initialize(character);

            var buff1 = new StatusEffectInstance(StatusType.Buff, StatTarget.Attack, 10, 2);
            var buff2 = new StatusEffectInstance(StatusType.Buff, StatTarget.Speed, 5, 2);

            character.AddStatus(buff1);
            character.AddStatus(buff2);
            hpBar.Refresh();

            Assert.AreEqual(1, statusIconContainer.childCount, "Expected exactly 1 icon since both are Buffs.");
            var trigger = statusIconContainer.GetChild(0).GetComponent<Nevergreen.UI.StatusIconTooltipTrigger>();
            Assert.IsNotNull(trigger);
        }

        [Test]
        public void HPBar_Refresh_InstantiatesStatusIcons()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Bleed, icon = sprite });

            hpBar.Initialize(character);
            
            // Container should be empty initially
            Assert.AreEqual(0, statusIconContainer.childCount);

            // Apply status
            var bleedStatus = new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 3);
            character.AddStatus(bleedStatus);
            hpBar.Refresh();

            // HPBar should have instantiated 1 icon
            Assert.AreEqual(1, statusIconContainer.childCount);
            
            var instIcon = statusIconContainer.GetChild(0).GetComponent<Image>();
            Assert.IsNotNull(instIcon);
            Assert.AreEqual(sprite, instIcon.sprite);
        }

        [Test]
        public void HPBar_Refresh_GroupsSameStatusType()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Bleed, icon = sprite });

            hpBar.Initialize(character);

            // Apply two bleeds
            character.AddStatus(new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 3));
            character.AddStatus(new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 5, 2));
            hpBar.Refresh();

            // Should still only instantiate 1 icon due to grouping by type
            Assert.AreEqual(1, statusIconContainer.childCount);
        }

        [Test]
        public void HPBar_Refresh_RemovesExpiredIcons()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Bleed, icon = sprite });

            hpBar.Initialize(character);

            var bleedStatus = new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 1);
            character.AddStatus(bleedStatus);
            hpBar.Refresh();

            Assert.AreEqual(1, statusIconContainer.childCount);

            // Tick duration so it expires
            StatusProcessor.TickDurations(character, 0);
            hpBar.Refresh();

        // Icon should be removed
            Assert.AreEqual(0, statusIconContainer.childCount);
        }

        [Test]
        public void StatusIcon_Hover_TriggersGlobalEvent()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Bleed, icon = sprite });

            // Add the trigger component to the prefab before instantiation
            statusIconPrefab.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            hpBar.Initialize(character);
            var bleedStatus = new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 1);
            character.AddStatus(bleedStatus);
            hpBar.Refresh();

            var instIcon = statusIconContainer.GetChild(0).gameObject;
            var trigger = instIcon.GetComponent<Nevergreen.UI.StatusIconTooltipTrigger>();
            Assert.IsNotNull(trigger, "Trigger should be attached to instantiated icon.");

            bool showEventFired = false;
            bool hideEventFired = false;

            System.Action<Nevergreen.UI.StatusIconTooltipTrigger> onShow = t => { if (t == trigger) showEventFired = true; };
            System.Action<Nevergreen.UI.StatusIconTooltipTrigger> onHide = t => { if (t == trigger) hideEventFired = true; };

            Nevergreen.UI.TooltipEvents.OnShowStatusTooltip += onShow;
            Nevergreen.UI.TooltipEvents.OnHideStatusTooltip += onHide;

            try
            {
                trigger.OnPointerEnter(null);
                Assert.IsTrue(showEventFired, "OnShowStatusTooltip should be fired on pointer enter.");

                trigger.OnPointerExit(null);
                Assert.IsTrue(hideEventFired, "OnHideStatusTooltip should be fired on pointer exit.");
            }
            finally
            {
                Nevergreen.UI.TooltipEvents.OnShowStatusTooltip -= onShow;
                Nevergreen.UI.TooltipEvents.OnHideStatusTooltip -= onHide;
            }
        }

        [Test]
        public void StatusTooltipDisplay_FiltersByHPBar()
        {
            var sprite = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero);
            config.statusIcons.Add(new StatusIconMapping { statusType = StatusType.Bleed, icon = sprite });
            statusIconPrefab.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            // Setup a local tooltip on the HPBar
            var visualPanelGO = new GameObject("VisualPanel");
            visualPanelGO.transform.SetParent(hpBarGO.transform, false);

            var tooltipDisplay = hpBarGO.AddComponent<Nevergreen.UI.StatusTooltipDisplay>();
            // Use reflection to set private serialized fields for the test
            var visualPanelField = typeof(Nevergreen.UI.StatusTooltipDisplay).GetField("visualPanel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            visualPanelField.SetValue(tooltipDisplay, visualPanelGO);

            // Initialize tooltip (Awake/OnEnable equivalent)
            visualPanelGO.SetActive(false);
            var onEnableMethod = typeof(Nevergreen.UI.StatusTooltipDisplay).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onEnableMethod.Invoke(tooltipDisplay, null);

            hpBar.Initialize(character);
            var bleedStatus = new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 1);
            character.AddStatus(bleedStatus);
            hpBar.Refresh();

            var trigger = statusIconContainer.GetChild(0).GetComponent<Nevergreen.UI.StatusIconTooltipTrigger>();
            
            // Hover enter
            trigger.OnPointerEnter(null);
            Assert.IsTrue(visualPanelGO.activeSelf, "Visual panel should be active after valid hover enter.");

            // Hover exit
            trigger.OnPointerExit(null);
            Assert.IsFalse(visualPanelGO.activeSelf, "Visual panel should be inactive after valid hover exit.");

            // Create a fake trigger that doesn't belong to this HPBar
            var fakeIcon = new GameObject("FakeIcon");
            var fakeTrigger = fakeIcon.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();
            fakeTrigger.Initialize(bleedStatus);

            // Hover fake trigger
            fakeTrigger.OnPointerEnter(null);
            Assert.IsFalse(visualPanelGO.activeSelf, "Visual panel should not activate for a trigger from another HPBar.");

            Object.DestroyImmediate(tooltipDisplay);
            Object.DestroyImmediate(fakeIcon);
        }

        [Test]
        public void StatusTooltipDisplay_FormatsTooltipText_Correctly()
        {
            var textGO = new GameObject("Text");
            var tooltipText = textGO.AddComponent<TextMeshProUGUI>();

            var tooltipDisplay = hpBarGO.AddComponent<Nevergreen.UI.StatusTooltipDisplay>();
            var textField = typeof(Nevergreen.UI.StatusTooltipDisplay).GetField("tooltipText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            textField.SetValue(tooltipDisplay, tooltipText);

            var onEnableMethod = typeof(Nevergreen.UI.StatusTooltipDisplay).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onEnableMethod.Invoke(tooltipDisplay, null);

            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(hpBarGO.transform, false);
            var trigger = iconGO.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            void TestFormat(StatusEffectInstance status, string expectedText)
            {
                trigger.Initialize(status);
                trigger.OnPointerEnter(null);
                Assert.AreEqual(expectedText, tooltipText.text, $"Formatting failed for {status.type}");
            }

            // Bleed
            TestFormat(new StatusEffectInstance(StatusType.Bleed, StatTarget.Attack, 10, 3) { damagePerTick = 10 }, "10 dmg for 3 turns");
            
            // Buff/Debuff
            TestFormat(new StatusEffectInstance(StatusType.Buff, StatTarget.Attack, 15, 2, AmplitudeType.Default), "+15% Attack for 2 turns");
            TestFormat(new StatusEffectInstance(StatusType.Buff, StatTarget.CritChance, 15, 2, AmplitudeType.Default), "+15 CritChance for 2 turns");
            TestFormat(new StatusEffectInstance(StatusType.Debuff, StatTarget.Speed, 15, 2, AmplitudeType.Percentage), "-15% Speed for 2 turns");
            TestFormat(new StatusEffectInstance(StatusType.Debuff, StatTarget.Speed, 15, 2, AmplitudeType.Flat), "-15 Speed for 2 turns");

            // Guard
            var guardedAlly = CombatTestHelper.CreateCombatCharacter("GuardedAlly", Team.Player, 2, maxHP: 50);
            var guardStatus = new Nevergreen.Combat.GuardStatusInstance(character, guardedAlly, 2);
            TestFormat(guardStatus, $"Guarding {guardedAlly.DisplayName} for 2 turns");
            Object.DestroyImmediate(guardedAlly.gameObject);

            // HealReceivedReduction
            TestFormat(new StatusEffectInstance(StatusType.HealReceivedReduction, StatTarget.Speed, 50, 2), "Heal received -50% for 2 turns");

            // BleedOnAttack
            TestFormat(new Nevergreen.Combat.BleedOnAttackStatusInstance(null, 2, 5, 3, 25f), "Attacks apply Bleed(25% chance) for 2 turns");
            
            // Burn
            TestFormat(new StatusEffectInstance(StatusType.Burn, StatTarget.Speed, 5, 2) { damagePerTick = 5 }, "5dmg, dmg + 1 each turn, for 2 turns");

            // SkillBoost
            TestFormat(new Nevergreen.Combat.SkillBoostStatusInstance("slash", 50, 2, "Slash"), "Slash + 50% dmg for 2 turns");

            Object.DestroyImmediate(tooltipDisplay);
            Object.DestroyImmediate(textGO);
            Object.DestroyImmediate(iconGO);
        }

        [Test]
        public void StatusTooltipDisplay_FormatsGroupedTooltipText_Correctly()
        {
            var textGO = new GameObject("Text");
            var tooltipText = textGO.AddComponent<TextMeshProUGUI>();

            var tooltipDisplay = hpBarGO.AddComponent<Nevergreen.UI.StatusTooltipDisplay>();
            var textField = typeof(Nevergreen.UI.StatusTooltipDisplay).GetField("tooltipText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            textField.SetValue(tooltipDisplay, tooltipText);

            var onEnableMethod = typeof(Nevergreen.UI.StatusTooltipDisplay).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onEnableMethod.Invoke(tooltipDisplay, null);

            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(hpBarGO.transform, false);
            var trigger = iconGO.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            void TestFormat(StatusEffectInstance triggerStatus, string expectedText)
            {
                trigger.Initialize(triggerStatus);
                trigger.OnPointerEnter(null);
                Assert.AreEqual(expectedText, tooltipText.text);
            }

            // Buff Grouping
            var buff1 = new StatusEffectInstance(StatusType.Buff, StatTarget.Attack, 10, 2);
            var buff2 = new StatusEffectInstance(StatusType.Buff, StatTarget.Attack, 15, 3);
            var buff3 = new StatusEffectInstance(StatusType.Buff, StatTarget.Speed, 5, 1);
            var skillBoost1 = new Nevergreen.Combat.SkillBoostStatusInstance("slash", 50, 2, "Slash");
            var skillBoost2 = new Nevergreen.Combat.SkillBoostStatusInstance("slash", 20, 3, "Slash");

            character.AddStatus(buff1);
            character.AddStatus(buff2);
            character.AddStatus(buff3);
            character.AddStatus(skillBoost1);
            character.AddStatus(skillBoost2);

            // Triggering with buff1 should display all buffs formatted and grouped
            string expectedBuffsActual = "+25% Attack for 3 turns\n+5% Speed for 1 turns\nSlash + 70% dmg for 3 turns".Replace("\n", System.Environment.NewLine);
            TestFormat(buff1, expectedBuffsActual);

            character.statusEffects.Clear();

            // HealReceivedReduction Grouping
            var hrr1 = new StatusEffectInstance(StatusType.HealReceivedReduction, StatTarget.Speed, 20, 2);
            var hrr2 = new StatusEffectInstance(StatusType.HealReceivedReduction, StatTarget.Speed, 30, 4);
            character.AddStatus(hrr1);
            character.AddStatus(hrr2);

            TestFormat(hrr1, "Heal received -50% for 4 turns");

            character.statusEffects.Clear();

            // BleedOnAttack Grouping
            var boa1 = new Nevergreen.Combat.BleedOnAttackStatusInstance(null, 2, 5, 3, 25f);
            var boa2 = new Nevergreen.Combat.BleedOnAttackStatusInstance(null, 3, 5, 2, 50f);
            character.AddStatus(boa1);
            character.AddStatus(boa2);

            string expectedBoa = "Attacks apply Bleed(25% chance) for 2 turns\nAttacks apply Bleed(50% chance) for 3 turns".Replace("\n", System.Environment.NewLine);
            TestFormat(boa1, expectedBoa);

            Object.DestroyImmediate(tooltipDisplay);
            Object.DestroyImmediate(textGO);
            Object.DestroyImmediate(iconGO);
        }

        [Test]
        public void StatusTooltipDisplay_FormatTooltipText_AggregatesAmplitudesCorrectly()
        {
            var textGO = new GameObject("Text");
            var tooltipText = textGO.AddComponent<TextMeshProUGUI>();

            var tooltipDisplay = hpBarGO.AddComponent<Nevergreen.UI.StatusTooltipDisplay>();
            var textField = typeof(Nevergreen.UI.StatusTooltipDisplay).GetField("tooltipText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            textField.SetValue(tooltipDisplay, tooltipText);

            var onEnableMethod = typeof(Nevergreen.UI.StatusTooltipDisplay).GetMethod("OnEnable", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onEnableMethod.Invoke(tooltipDisplay, null);

            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(hpBarGO.transform, false);
            var trigger = iconGO.AddComponent<Nevergreen.UI.StatusIconTooltipTrigger>();

            void TestFormat(StatusEffectInstance status, string expectedText)
            {
                trigger.Initialize(status);
                trigger.OnPointerEnter(null);
                Assert.AreEqual(expectedText, tooltipText.text, $"Formatting failed for {status.type}");
            }

            hpBar.Initialize(character);

            // Test 1: Bleed (Aggregation by StatusType)
            character.statusEffects.Clear();
            var bleed1 = new StatusEffectInstance(StatusType.Bleed, StatTarget.Speed, 10, 3) { damagePerTick = 10 };
            var bleed2 = new StatusEffectInstance(StatusType.Bleed, StatTarget.Speed, 5, 2) { damagePerTick = 5 };
            character.AddStatus(bleed1);
            character.AddStatus(bleed2);
            TestFormat(bleed1, "15 dmg for 3 turns");

            // Test 2: Buff (Aggregation by StatusType and TargetStat)
            character.statusEffects.Clear();
            var buffSpeed1 = new StatusEffectInstance(StatusType.Buff, StatTarget.Speed, 10, 3, AmplitudeType.Flat);
            var buffSpeed2 = new StatusEffectInstance(StatusType.Buff, StatTarget.Speed, 15, 2, AmplitudeType.Flat);
            var buffAttack = new StatusEffectInstance(StatusType.Buff, StatTarget.Attack, 20, 2, AmplitudeType.Percentage);
            character.AddStatus(buffSpeed1);
            character.AddStatus(buffSpeed2);
            character.AddStatus(buffAttack);
            string expectedAggregatedBuffsActual = "+25 Speed for 3 turns\n+20% Attack for 2 turns".Replace("\n", System.Environment.NewLine);
            TestFormat(buffSpeed1, expectedAggregatedBuffsActual);

            // Test 3: SkillBoostStatusInstance (Aggregation by targetSkillId)
            character.statusEffects.Clear();
            var skillBoost1 = new Nevergreen.Combat.SkillBoostStatusInstance("slash", 20, 3, "Slash");
            var skillBoost2 = new Nevergreen.Combat.SkillBoostStatusInstance("slash", 10, 2, "Slash");
            var skillBoost3 = new Nevergreen.Combat.SkillBoostStatusInstance("stab", 50, 2, "Stab");
            character.AddStatus(skillBoost1);
            character.AddStatus(skillBoost2);
            character.AddStatus(skillBoost3);
            string expectedAggregatedSkillBoosts = "Slash + 30% dmg for 3 turns\nStab + 50% dmg for 2 turns".Replace("\n", System.Environment.NewLine);
            TestFormat(skillBoost1, expectedAggregatedSkillBoosts);

            // Test 4: HealReceivedReduction (Aggregation by StatusType)
            character.statusEffects.Clear();
            var healDebuff1 = new Nevergreen.Combat.HealReceivedDebuffStatusInstance(null, 20, 3);
            var healDebuff2 = new Nevergreen.Combat.HealReceivedDebuffStatusInstance(null, 30, 2);
            character.AddStatus(healDebuff1);
            character.AddStatus(healDebuff2);
            TestFormat(healDebuff1, "Heal received -50% for 3 turns");

            // Test 5: Riposte (No aggregation, static string)
            character.statusEffects.Clear();
            var riposte = new StatusEffectInstance(StatusType.Riposte, StatTarget.Speed, 50, 3);
            character.AddStatus(riposte);
            TestFormat(riposte, "Counter when attacked for 3 turns");

            Object.DestroyImmediate(tooltipDisplay);
            Object.DestroyImmediate(textGO);
            Object.DestroyImmediate(iconGO);
        }
    }
}
