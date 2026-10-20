#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class KnockbackSkillEffect : SkillEffectDefinition
    {
        [SerializeField, Min(0f)] private float m_Distance = 1f;

        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            bool applied = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null || target.IsDead || target == context.Owner) continue;
                Vector3 direction = target.GroundPosition - context.Owner.GroundPosition;
                direction.y = 0f;
                if (direction.sqrMagnitude <= 0.0001f) continue;
                target.ApplyForcedMovement(target.GroundPosition + direction.normalized * m_Distance);
                context.Owner.LogCombatEvent(SkillCombatLogUtility.GetSkillLogName(context.Runtime),
                    target, $"넉백 요청 (거리 {m_Distance:0.##})");
                applied = true;
            }
            return applied ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }
    }
}
#endif
