#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;
namespace InTheArena.Unit
{
    [Serializable]
    public sealed class DefenseRankReductionSkillEffect : SkillEffectDefinition
    {
        [SerializeField, Range(-2, -1)] private int m_Stages = -1;
        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            bool applied = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null || target.IsDead || target.Team == context.Owner.Team) continue;
                float before = target.CurrentDefense;
                applied |= target.ChangeStatRank(UnitRankStat.Defense, m_Stages) != 0;
                context.Owner.LogDefenseReduction(SkillCombatLogUtility.GetSkillLogName(context.Runtime),
                    target, Mathf.Max(0, before - target.CurrentDefense), before, target.CurrentDefense);
            }
            return applied ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }
    }
}
#endif
