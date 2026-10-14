#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class BasicAttackReductionStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField, Range(-2, -1)] private int m_Stages = -1;
        public override bool ClearsOnBattleEnd => true;
        public override void OnApply(StatusEffectRuntime runtime)
        {
            runtime.IntState = m_Stages;
            runtime.Owner.AdjustTemporaryStatRank(UnitRankStat.BasicAttackPower, runtime.IntState);
        }
        public override void OnRemove(StatusEffectRuntime runtime, bool expired)
            => runtime.Owner?.AdjustTemporaryStatRank(UnitRankStat.BasicAttackPower, -runtime.IntState);
    }
}
#endif
