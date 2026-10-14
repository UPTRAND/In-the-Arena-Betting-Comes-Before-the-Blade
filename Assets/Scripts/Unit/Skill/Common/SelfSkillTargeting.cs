#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SelfSkillTargeting : SkillTargetingDefinition
    {
        public override bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result)
        {
            return owner != null && result.Add(owner);
        }

        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
            => owner != null && !owner.IsDead && targets != null &&
               targets.Count == 1 && targets[0].Unit == owner;
    }
}
#endif
