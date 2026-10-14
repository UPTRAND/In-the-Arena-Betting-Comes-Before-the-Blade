#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class RetryReviveSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField, Range(.01f, 1f)] private float m_HealthRatio = .4f;
        [NonSerialized] private bool m_Consumed;
        public override bool TryPreventDeath(SkillRuntime runtime, out float healthRatio)
        {
            healthRatio = m_HealthRatio;
            if (m_Consumed) return false;
            m_Consumed = true;
            runtime.CommitPassiveSuccess();
            return true;
        }
    }
}
#endif
