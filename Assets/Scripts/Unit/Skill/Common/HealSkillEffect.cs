#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class HealSkillEffect : SkillEffectDefinition
    {
        [SerializeField, Min(0f)] private float m_BaseHeal = 10f;
        [SerializeField, Min(0f)] private float m_AttackPowerRatio;
        [SerializeField, Range(0f, 1f)] private float m_MaxHealthRatio;
        [SerializeField] private GameObject m_HealVfxPrefab;
        [SerializeField] private Vector3 m_HealVfxOffset;
        [SerializeField, Min(0f)] private float m_HealVfxScale = 1f;
        [SerializeField, Min(0f)] private float m_HealVfxDuration;

        /// <summary>실제 회복량이 있는 대상에게만 연출을 요청하고 성공을 반환합니다.</summary>
        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            bool applied = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null || target.IsDead || target.Team != context.Owner.Team) continue;
                float amount = m_BaseHeal + context.Owner.CurrentAttackPower * m_AttackPowerRatio +
                               target.MaxHp * m_MaxHealthRatio;
                var heal = new HealContext
                {
                    Source = new UnitHandle(context.Owner),
                    Target = target,
                    Amount = amount,
                    IsSkill = true,
                    IsReaction = context.IsReaction
                };
                float actualHeal = target.Heal(in heal);
                if (actualHeal <= 0f)
                {
                    continue;
                }

                SkillVfxUtility.TryRequest(
                    m_HealVfxPrefab,
                    target == context.Owner ? SkillVfxSpawnPosition.CasterCastAnchor : SkillVfxSpawnPosition.TargetHitAnchor,
                    m_HealVfxOffset,
                    context.Owner,
                    context.Targets,
                    target,
                    target.HitPosition,
                    m_HealVfxScale,
                    m_HealVfxDuration);
                context.Owner.LogCombatAction(
                    SkillCombatLogUtility.GetSkillLogName(context.Runtime),
                    target,
                    actualHeal,
                    "회복");
                applied = true;
            }
            return applied ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }
    }
}
#endif
