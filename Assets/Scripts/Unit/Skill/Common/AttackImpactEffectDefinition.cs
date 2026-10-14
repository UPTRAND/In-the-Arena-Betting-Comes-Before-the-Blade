#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public abstract class AttackImpactEffectDefinition
    {
        public abstract bool Apply(in BasicAttackImpactContext context);
        public virtual bool IsValid(UnityEngine.Object context) => true;

        protected static float ApplyDamage(
            in ProjectileImpactPayload payload,
            Unit target,
            float multiplier)
        {
            if (target == null || target.IsDead || target.Team == payload.SourceTeam) return 0f;
            var damage = new DamageContext
            {
                Source = payload.Source,
                Target = target,
                Amount = payload.Damage * Mathf.Max(0f, multiplier),
                IsCritical = payload.IsCritical,
                IsSkill = payload.IsSkill,
                IsReaction = payload.IsReaction
            };
            float applied = target.ApplyDamage(in damage);
            if (!payload.IsSkill && applied > 0f)
                payload.Source.Unit?.NotifyBasicAttackHit(target, applied, payload.IsCritical, payload.IsReaction);
            return applied;
        }
    }
}
#endif
