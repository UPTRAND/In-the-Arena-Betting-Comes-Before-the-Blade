#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class DamageSkillEffect : SkillEffectDefinition
    {
        [SerializeField, Min(0f)] private float m_BaseDamage = 10f;
        [SerializeField, Min(0f)] private float m_AttackPowerRatio;
        [SerializeField, Range(0f, 1f)] private float m_CriticalChance;
        [SerializeField] private GameObject m_ImpactVfxPrefab;
        [SerializeField] private Vector3 m_ImpactVfxOffset;
        [SerializeField, Min(0f)] private float m_ImpactVfxScale = 1f;
        [SerializeField, Min(0f)] private float m_ImpactVfxDuration;

        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            bool applied = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null || target.IsDead || target.Team == context.Owner.Team) continue;
                float amount = m_BaseDamage + context.Owner.CurrentAttackPower * m_AttackPowerRatio;
                var damage = new DamageContext
                {
                    Source = new UnitHandle(context.Owner),
                    Target = target,
                    Amount = amount,
                    IsCritical = UnityEngine.Random.value < m_CriticalChance,
                    IsSkill = true,
                    IsReaction = context.IsReaction
                };
                float actualDamage = target.ApplyDamage(in damage);
                if (actualDamage <= 0f) continue;
                SkillVfxUtility.TryRequest(
                    m_ImpactVfxPrefab,
                    SkillVfxSpawnPosition.TargetHitAnchor,
                    m_ImpactVfxOffset,
                    context.Owner,
                    context.Targets,
                    target,
                    target.HitPosition,
                    m_ImpactVfxScale,
                    m_ImpactVfxDuration);
                context.Owner.LogCombatAction(
                    SkillCombatLogUtility.GetSkillLogName(context.Runtime),
                    target,
                    actualDamage,
                    "피해");
                applied = true;
            }
            return applied ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }
    }
}
#endif
