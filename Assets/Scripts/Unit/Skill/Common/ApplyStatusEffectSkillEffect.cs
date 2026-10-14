#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class ApplyStatusEffectSkillEffect : SkillEffectDefinition
    {
        [SerializeField] private StatusEffectData m_StatusEffect;
        [SerializeField] private float m_DurationOverride = -1f;

        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            if (m_StatusEffect == null) return SkillExecutionResult.NoEffect;
            bool applied = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null || target.IsDead) continue;
                applied |= target.ApplyStatusEffect(m_StatusEffect, context.Owner, m_DurationOverride) != null;
            }
            return applied ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }
    }
}
#endif
