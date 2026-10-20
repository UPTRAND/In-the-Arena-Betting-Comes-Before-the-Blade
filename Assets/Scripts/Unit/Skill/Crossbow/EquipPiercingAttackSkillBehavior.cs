#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class EquipPiercingAttackSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField] private BasicAttackData m_AttackData;
        public override void OnCreated(SkillRuntime runtime)
        {
            Unit owner = runtime.Owner;
            UnitStat stat = owner.UnitData.BaseStat;
            owner.SetWeaponOverride(m_AttackData, stat.attackPower, stat.attackSpeed, stat.attackRange);
        }
        public override void OnRemoved(SkillRuntime runtime) => runtime.Owner?.ClearWeaponOverride();
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger != SkillTriggerType.OnBattleStart) return;
            runtime.Owner.LogCombatEvent(SkillCombatLogUtility.GetSkillLogName(runtime), runtime.Owner,
                "전투 시작: 관통 기본 공격 사용");
        }
        public override void CollectProjectilePrefabs(List<GameObject> output) => m_AttackData?.CollectProjectilePrefabs(output);
    }
}
#endif
