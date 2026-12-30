using System;
using UnityEngine;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    public enum AutoActionTrigger
    {
        BattleStart,
        RoundStart,
        RoundEnd
    }

    [Serializable]
    public class AutoActionEntry
    {
        [Tooltip("Skill executed automatically when this entry triggers.")]
        public SkillData skill;

        [Tooltip("Lifecycle event that triggers this auto action.")]
        public AutoActionTrigger trigger = AutoActionTrigger.RoundStart;

        [Tooltip("For RoundStart / RoundEnd: execute every N rounds (<= 0 disables firing). Ignored for BattleStart.")]
        public int roundInterval = 1;

        [Tooltip("For RoundStart / RoundEnd: first round number on which this entry can fire. Ignored for BattleStart.")]
        public int startRound = 1;
    }
}

