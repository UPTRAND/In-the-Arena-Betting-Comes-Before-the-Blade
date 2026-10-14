#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public enum SkillTriggerType
    {
        OnAttack = 0,
        OnDamaged = 1,
        OnKill = 2,
        OnLowHealth = 3,
        OnBattleStart = 4,
        OnBattleEnd = 5,
        Always = 6
    }
}
#endif
