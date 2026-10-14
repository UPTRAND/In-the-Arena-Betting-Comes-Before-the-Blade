#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class ShieldStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField, Min(0f)] private float m_ShieldAmount = 25f;
        [SerializeField, Min(0f)] private float m_MaxHealthRatio;

        public override void OnApply(StatusEffectRuntime runtime)
        {
            runtime.FloatState = m_ShieldAmount +
                                 (runtime.Owner != null ? runtime.Owner.MaxHp * m_MaxHealthRatio : 0f);
        }

        public override void OnStacksChanged(StatusEffectRuntime runtime, int previous, int current)
        {
            int added = Mathf.Max(0, current - previous);
            if (added <= 0) return;
            runtime.FloatState += added * (m_ShieldAmount +
                (runtime.Owner != null ? runtime.Owner.MaxHp * m_MaxHealthRatio : 0f));
        }

        public override void ModifyIncomingDamage(StatusEffectRuntime runtime, ref DamageContext context)
        {
            if (context.Amount <= 0f || runtime.FloatState <= 0f) return;
            float absorbed = Mathf.Min(runtime.FloatState, context.Amount);
            runtime.FloatState -= absorbed;
            context.Amount -= absorbed;
            context.ShieldAbsorbed += absorbed;
            runtime.Owner?.OnShieldAbsorbCallback(absorbed);
            if (runtime.FloatState <= 0f)
            {
                runtime.Expire();
            }
        }
    }
}
#endif
