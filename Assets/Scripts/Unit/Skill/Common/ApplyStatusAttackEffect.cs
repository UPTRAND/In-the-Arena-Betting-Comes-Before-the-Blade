#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class ApplyStatusAttackEffect : AttackImpactEffectDefinition
    {
        [SerializeField] private StatusEffectData m_StatusEffect;
        [SerializeField] private float m_DurationOverride = -1f;

        public override bool Apply(in BasicAttackImpactContext context)
        {
            Unit target = context.PrimaryTarget;
            return m_StatusEffect != null && target != null && !target.IsDead &&
                   target.ApplyStatusEffect(
                       m_StatusEffect,
                       context.Payload.Source.Unit,
                       m_DurationOverride) != null;
        }

        public override bool IsValid(UnityEngine.Object context)
        {
            if (m_StatusEffect != null) return true;
            Debug.LogError($"[BasicAttackData] {context.name}: 적용할 상태효과가 없습니다.", context);
            return false;
        }
    }
}
#endif
