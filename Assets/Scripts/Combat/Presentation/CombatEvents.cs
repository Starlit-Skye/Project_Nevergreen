using System.Collections.Generic;
using Nevergreen.Data;
using UnityEngine;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Immutable snapshot of a grouped status icon for passive HPBar rendering.
    /// </summary>
    public readonly struct StatusIconSnapshot
    {
        public readonly StatusType StatusType;
        public readonly int StackCount;
        public readonly StatusEffectInstance Representative;

        public StatusIconSnapshot(StatusType statusType, int stackCount, StatusEffectInstance representative)
        {
            StatusType = statusType;
            StackCount = stackCount;
            Representative = representative;
        }
    }

    /// <summary>
    /// Immutable snapshot of a skill's presentation metadata so temporary SkillData
    /// instances (such as Riposte counters) can be safely destroyed before presentation.
    /// </summary>
    public readonly struct SkillSnapshot
    {
        public readonly string SkillId;
        public readonly string DisplayName;
        public readonly AnimationClip AnimationClip;
        public readonly AudioClip Sfx;
        public readonly TargetScope TargetScope;
        public readonly bool IsDamage;
        public readonly bool IsHeal;
        public readonly bool IsCounter;

        public bool IsStatusSkill => !IsDamage && !IsHeal;

        public SkillSnapshot(SkillData skill, bool isCounter)
        {
            SkillId = skill != null ? skill.skillId : string.Empty;
            DisplayName = skill != null ? skill.displayName : string.Empty;
            AnimationClip = skill != null ? skill.animationClip : null;
            Sfx = skill != null ? skill.sfx : null;
            TargetScope = skill != null ? skill.targetScope : TargetScope.Enemies;
            IsDamage = skill != null && skill.modifier != null && skill.modifier.IsDamage;
            IsHeal = skill != null && skill.modifier != null && skill.modifier.IsHeal;
            IsCounter = isCounter;
        }
    }

    /// <summary>
    /// Base type for immutable combat timeline events recorded during simulation.
    /// </summary>
    public abstract class CombatEvent
    {
        public CombatCharacter Target { get; }

        protected CombatEvent(CombatCharacter target)
        {
            Target = target;
        }
    }

    public sealed class DamageEvent : CombatEvent
    {
        public int Amount { get; }
        public int HpBefore { get; }
        public int HpAfter { get; }
        public int MaxHP { get; }
        public bool IsPileTarget { get; }
        public bool Lethal { get; }

        public DamageEvent(CombatCharacter target, int amount, int hpBefore, int hpAfter, int maxHP, bool isPileTarget, bool lethal)
            : base(target)
        {
            Amount = amount;
            HpBefore = hpBefore;
            HpAfter = hpAfter;
            MaxHP = maxHP;
            IsPileTarget = isPileTarget;
            Lethal = lethal;
        }
    }

    public sealed class HealEvent : CombatEvent
    {
        public int Amount { get; }
        public int HpBefore { get; }
        public int HpAfter { get; }
        public int MaxHP { get; }

        public HealEvent(CombatCharacter target, int amount, int hpBefore, int hpAfter, int maxHP)
            : base(target)
        {
            Amount = amount;
            HpBefore = hpBefore;
            HpAfter = hpAfter;
            MaxHP = maxHP;
        }
    }

    public sealed class HitResolvedEvent : CombatEvent
    {
        public CombatCharacter User { get; }
        public CombatCharacter OriginalTarget { get; }
        public bool DidHit { get; }
        public bool IsCritical { get; }
        public int Value { get; }
        public bool IsHeal { get; }
        public bool IsStatusSkill { get; }

        public HitResolvedEvent(
            CombatCharacter user,
            CombatCharacter originalTarget,
            CombatCharacter finalTarget,
            bool didHit,
            bool isCritical,
            int value,
            bool isHeal,
            bool isStatusSkill)
            : base(finalTarget)
        {
            User = user;
            OriginalTarget = originalTarget;
            DidHit = didHit;
            IsCritical = isCritical;
            Value = value;
            IsHeal = isHeal;
            IsStatusSkill = isStatusSkill;
        }
    }

    public sealed class StatusAppliedEvent : CombatEvent
    {
        public StatusType StatusType { get; }
        public bool Succeeded { get; }
        public StatTarget? TargetStat { get; }

        public StatusAppliedEvent(CombatCharacter target, StatusType statusType, bool succeeded, StatTarget? targetStat)
            : base(target)
        {
            StatusType = statusType;
            Succeeded = succeeded;
            TargetStat = targetStat;
        }
    }

    public sealed class PeriodicEffectEvent : CombatEvent
    {
        public StatusType StatusType { get; }
        public int Amount { get; }

        public PeriodicEffectEvent(CombatCharacter target, StatusType statusType, int amount)
            : base(target)
        {
            StatusType = statusType;
            Amount = amount;
        }
    }

    public sealed class StatsChangedEvent : CombatEvent
    {
        public int CurrentHP { get; }
        public int MaxHP { get; }
        public bool ShowIcons { get; }
        public IReadOnlyList<StatusIconSnapshot> Icons { get; }

        public StatsChangedEvent(CombatCharacter target, int currentHP, int maxHP, bool showIcons, IReadOnlyList<StatusIconSnapshot> icons)
            : base(target)
        {
            CurrentHP = currentHP;
            MaxHP = maxHP;
            ShowIcons = showIcons;
            Icons = icons;
        }
    }

    public sealed class DefeatedEvent : CombatEvent
    {
        public bool WasCritical { get; }

        public DefeatedEvent(CombatCharacter target, bool wasCritical)
            : base(target)
        {
            WasCritical = wasCritical;
        }
    }

    public sealed class CharacterDestroyedEvent : CombatEvent
    {
        public CharacterDestroyedEvent(CombatCharacter target)
            : base(target)
        {
        }
    }
}

