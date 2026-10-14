#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class LifeStealSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField, Range(0f, 1f)] private float m_LifeStealRatio = 0.15f;

        /// <summary>공격으로 준 피해의 일부만큼 회복하고 실제 회복 시 쿨다운을 시작합니다.</summary>
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger != SkillTriggerType.OnAttack || context.Amount <= 0f)
            {
                return;
            }

            Unit owner = runtime.Owner;
            if (owner == null || owner.IsDead)
            {
                return;
            }

            var heal = new HealContext
            {
                Source = new UnitHandle(owner),
                Target = owner,
                Amount = context.Amount * m_LifeStealRatio,
                IsSkill = true,
                IsReaction = context.IsReaction
            };

            if (owner.Heal(in heal) > 0f)
            {
                runtime.CommitPassiveSuccess();
            }
        }
    }
}
#endif
