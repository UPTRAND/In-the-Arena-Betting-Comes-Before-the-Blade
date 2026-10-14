#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class PrimaryDamageAttackEffect : AttackImpactEffectDefinition
    {
        [SerializeField, Min(0f)] private float m_DamageMultiplier = 1f;

        public override bool Apply(in BasicAttackImpactContext context)
            => ApplyDamage(context.Payload, context.PrimaryTarget, m_DamageMultiplier) > 0f;
    }
}
#endif
