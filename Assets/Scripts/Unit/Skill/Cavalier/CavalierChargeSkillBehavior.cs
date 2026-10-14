#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class CavalierChargeSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField] private StatusEffectData m_MoveBuff;
        [SerializeField] private StatusEffectData m_DefenseBuff;
        [SerializeField, Min(.1f)] private float m_ChargeDuration = 5f;
        [NonSerialized] private bool m_Started;
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger == SkillTriggerType.OnBattleEnd)
            {
                runtime.Owner.RemoveStatusEffects(m_MoveBuff);
                runtime.Owner.RemoveStatusEffects(m_DefenseBuff);
                return;
            }
            if (context.Trigger != SkillTriggerType.OnBattleStart || m_Started || runtime.Owner.IsDead) return;
            m_Started = true;
            runtime.Owner.ApplyStatusEffect(m_MoveBuff, runtime.Owner, m_ChargeDuration);
        }
    }
}
#endif
