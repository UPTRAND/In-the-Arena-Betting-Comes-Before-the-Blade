#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class PeriodicHealStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField, Min(0f)] private float m_Heal = 5f;
        [SerializeField, Min(0.05f)] private float m_Interval = 1f;

        public override void OnTick(StatusEffectRuntime runtime, float deltaTime)
        {
            runtime.CustomTimer += deltaTime;
            while (runtime.CustomTimer >= m_Interval)
            {
                runtime.CustomTimer -= m_Interval;
                Unit owner = runtime.Owner;
                if (owner == null || owner.IsDead) return;
                var heal = new HealContext
                {
                    Source = runtime.Caster,
                    Target = owner,
                    Amount = m_Heal * runtime.Stacks,
                    IsSkill = true,
                    IsReaction = false
                };
                owner.Heal(in heal);
            }
        }
    }
}
#endif
