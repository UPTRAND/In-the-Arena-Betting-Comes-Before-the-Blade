#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class GroundAtTargetSkillTargeting : SkillTargetingDefinition
    {
        [SerializeField] private SkillTargetRelation m_Relation = SkillTargetRelation.Enemy;

        public override bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result)
        {
            Vector3 position;
            Unit hint = request.TargetHint.Unit;
            if (request.HasGroundPosition)
                position = request.GroundPosition;
            else if (SkillTargetingUtility.MatchesRelation(owner, hint, m_Relation))
                position = hint.GroundPosition;
            else
            {
                Unit target = m_Relation == SkillTargetRelation.Enemy
                    ? UnitRegistry.FindBestTarget(owner, TargetPriorityType.Nearest, data.Range)
                    : owner;
                if (target == null) return false;
                position = target.GroundPosition;
            }

            position.y = owner.GroundPosition.y;
            if (!SkillTargetingUtility.IsInRange(owner, position, data.Range)) return false;
            result.SetGroundPosition(position);
            return true;
        }

        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
            => owner != null && !owner.IsDead && targets != null && targets.HasGroundPosition &&
               SkillTargetingUtility.IsInRange(owner, targets.GroundPosition, data.Range);
    }
}
#endif
