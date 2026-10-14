#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>Control effects refresh duration without shortening it or adding strength.</summary>
    [Serializable]
    public abstract class CrowdControlStatusBehavior : StatusEffectBehaviorDefinition
    {
        public override bool PreserveLongestDurationOnRefresh => true;
        public override bool ClearsOnBattleEnd => true;
    }
}
#endif
