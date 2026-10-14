#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct SkillEffectContext
    {
        public readonly SkillRuntime Runtime;
        public readonly Unit Owner;
        public readonly SkillTargetSet Targets;
        public readonly bool IsReaction;

        public SkillEffectContext(SkillRuntime runtime, Unit owner, SkillTargetSet targets, bool isReaction)
        {
            Runtime = runtime;
            Owner = owner;
            Targets = targets;
            IsReaction = isReaction;
        }
    }
}
#endif
