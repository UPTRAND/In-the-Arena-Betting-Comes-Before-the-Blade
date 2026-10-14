#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class TimedStatStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField] private UnitStat m_Modifier;
        public override bool ClearsOnBattleEnd => true;
        public override void OnApply(StatusEffectRuntime runtime)
            => runtime.Owner.ApplyStatModifier(m_Modifier, runtime.Data.EffectType == StatusEffectType.Buff);
        public override void OnRemove(StatusEffectRuntime runtime, bool expired)
            => runtime.Owner?.RemoveStatModifier(m_Modifier, runtime.Data.EffectType == StatusEffectType.Buff);
    }
}
#endif
