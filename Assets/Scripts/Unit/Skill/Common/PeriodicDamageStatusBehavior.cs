#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class PeriodicDamageStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField, Min(0f)] private float m_Damage = 5f;
        [SerializeField, Min(0.05f)] private float m_Interval = 1f;

        public override void OnTick(StatusEffectRuntime runtime, float deltaTime)
        {
            runtime.CustomTimer += deltaTime;
            while (runtime.CustomTimer >= m_Interval)
            {
                runtime.CustomTimer -= m_Interval;
                Unit owner = runtime.Owner;
                if (owner == null || owner.IsDead) return;
                var damage = new DamageContext
                {
                    Source = runtime.Caster,
                    Target = owner,
                    Amount = m_Damage * runtime.Stacks,
                    IsCritical = false,
                    IsSkill = true,
                    IsReaction = false
                };
                owner.ApplyDamage(in damage);
            }
        }
    }
}
#endif
