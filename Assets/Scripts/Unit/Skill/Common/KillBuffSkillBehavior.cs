#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class KillBuffSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField] private StatusEffectData m_Buff;
        [SerializeField] private float m_DurationOverride = -1f;

        /// <summary>처치한 유닛에게 지정한 버프를 적용합니다.</summary>
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger != SkillTriggerType.OnKill || m_Buff == null)
            {
                return;
            }

            Unit owner = runtime.Owner;
            if (owner != null && !owner.IsDead &&
                owner.ApplyStatusEffect(m_Buff, owner, m_DurationOverride) != null)
            {
                runtime.CommitPassiveSuccess();
            }
        }
    }
}
#endif
