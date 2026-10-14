#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class ChargeSpeedStatusBehavior : StatusEffectBehaviorDefinition
    {
        [SerializeField, Range(1, 2)] private int m_MoveStages = 2;
        [SerializeField] private StatusEffectData m_DefenseBuff;
        public override bool ClearsOnBattleEnd => true;
        public override void OnApply(StatusEffectRuntime runtime)
        {
            runtime.IntState = m_MoveStages;
            runtime.Owner.AdjustTemporaryStatRank(UnitRankStat.MoveSpeed, runtime.IntState);
        }
        public override void OnRemove(StatusEffectRuntime runtime, bool expired)
        {
            Unit owner = runtime.Owner;
            if (owner == null) return;
            owner.AdjustTemporaryStatRank(UnitRankStat.MoveSpeed, -runtime.IntState);
            if (expired && !owner.IsDead && !BattleSimulation.IsBattleFrozen)
                owner.ApplyStatusEffect(m_DefenseBuff, owner);
        }
    }
}
#endif
