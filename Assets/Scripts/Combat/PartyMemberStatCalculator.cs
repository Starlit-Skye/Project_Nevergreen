using System.Collections.Generic;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Computes effective (trait- and trinket-modified) stats for a <see cref="PartyMemberInfo"/>
    /// outside of combat, reusing the exact combat stat modification formula from <see cref="CombatCharacter"/>.
    /// </summary>
    public static class PartyMemberStatCalculator
    {
        /// <summary>
        /// Returns all 12 effective stats for the given party member after applying active
        /// Perfection, Imperfection, and Trinket passive stat modifiers, floor clamping, and
        /// Defense/Dodge caps from <paramref name="combatConfig"/> (or <see cref="GameDatabase.Instance"/>).
        /// Returns null if the member, its character template, or its level stat block is missing.
        /// </summary>
        public static CombatStats GetEffectiveStats(PartyMemberInfo member, CombatConfig combatConfig = null)
        {
            if (member == null || member.character == null)
            {
                return null;
            }

            var baseStatBlock = member.character.GetStatsForLevel(member.currentLevel);
            if (baseStatBlock == null)
            {
                return null;
            }

            var resolvedConfig = combatConfig ?? (GameDatabase.Instance != null ? GameDatabase.Instance.CombatConfig : null);

            var traitMod = new TraitStatModifier();

            if (member.perfections != null)
            {
                for (int i = 0; i < member.perfections.Count; i++)
                {
                    var traitData = member.perfections[i];
                    if (traitData != null)
                    {
                        var instance = new TraitInstance(traitData, null, null);
                        instance.ModifyStats(traitMod);
                    }
                }
            }

            if (member.imperfections != null)
            {
                for (int i = 0; i < member.imperfections.Count; i++)
                {
                    var traitData = member.imperfections[i];
                    if (traitData != null)
                    {
                        var instance = new TraitInstance(traitData, null, null);
                        instance.ModifyStats(traitMod);
                    }
                }
            }

            if (member.equippedTrinkets != null)
            {
                for (int i = 0; i < member.equippedTrinkets.Count; i++)
                {
                    var trinketData = member.equippedTrinkets[i];
                    if (trinketData != null)
                    {
                        var instance = new TrinketInstance(trinketData, null, null);
                        instance.ModifyStats(traitMod);
                    }
                }
            }

            var netPercent = new Dictionary<StatTarget, float>();
            foreach (var kvp in traitMod.percentBonuses)
            {
                netPercent[kvp.Key] = kvp.Value / 100f;
            }

            return CombatCharacter.ApplyStatModifiers(new CombatStats(baseStatBlock), netPercent, traitMod.flatBonuses, resolvedConfig);
        }

        /// <summary>
        /// Returns the effective Max HP for the given party member after applying all active
        /// Perfection, Imperfection, and Trinket passive stat modifiers. Clamped at minimum 1.
        /// </summary>
        public static int GetEffectiveMaxHP(PartyMemberInfo member)
        {
            var stats = GetEffectiveStats(member);
            return stats != null ? stats.maxHP : 1;
        }

        /// <summary>
        /// Clamps <see cref="PartyMemberInfo.currentHP"/> so it never exceeds effective Max HP.
        /// When <c>currentHP</c> is at or above effective Max HP, resets it to <c>null</c> (full health).
        /// Safely no-ops when character or stat blocks are unconfigured.
        /// </summary>
        public static void ClampCurrentHP(PartyMemberInfo member)
        {
            if (member == null || !member.currentHP.HasValue || member.character == null)
            {
                return;
            }

            if (member.character.statPerLevel == null || member.character.statPerLevel.Count == 0)
            {
                return;
            }

            int effectiveMaxHP = GetEffectiveMaxHP(member);
            if (member.currentHP.Value >= effectiveMaxHP)
            {
                member.currentHP = null;
            }
        }
    }
}
