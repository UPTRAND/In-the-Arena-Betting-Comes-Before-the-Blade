#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public abstract class SkillTargetingDefinition
    {
        public abstract bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result);

        public virtual bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
        {
            if (owner == null || owner.IsDead || targets == null) return false;
            for (int i = 0; i < targets.Count; i++)
            {
                Unit target = targets[i].Unit;
                if (target == null || target.IsDead) return false;
                if (!SkillTargetingUtility.IsInRange(owner, target.GroundPosition, data.Range)) return false;
            }
            return targets.Count > 0 || targets.HasGroundPosition;
        }
    }
}
#endif
