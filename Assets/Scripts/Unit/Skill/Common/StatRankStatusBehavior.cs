#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class StatRankStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField] private UnitRankStat m_Stat;
        [SerializeField, Range(-2, 2)] private int m_Stages = 1;
        public override bool ClearsOnBattleEnd => true;
        public override void OnApply(StatusEffectRuntime runtime)
        {
            runtime.IntState = m_Stages * runtime.Stacks;
            runtime.Owner.AdjustTemporaryStatRank(m_Stat, runtime.IntState);
        }
        public override void OnStacksChanged(StatusEffectRuntime runtime, int previous, int current)
        {
            int delta = m_Stages * (current - previous);
            runtime.IntState += delta;
            runtime.Owner.AdjustTemporaryStatRank(m_Stat, delta);
        }
        public override void OnRemove(StatusEffectRuntime runtime, bool expired)
            => runtime.Owner?.AdjustTemporaryStatRank(m_Stat, -runtime.IntState);
    }
}
#endif
