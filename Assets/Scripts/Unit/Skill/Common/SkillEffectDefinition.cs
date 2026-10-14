#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public abstract class SkillEffectDefinition
    {
        public abstract SkillExecutionResult Apply(in SkillEffectContext context);

        public virtual void CollectProjectilePrefabs(System.Collections.Generic.List<GameObject> output) { }
    }
}
#endif
