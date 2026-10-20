#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SummonWolfSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField] private UnitData m_SummonData;
        [SerializeField, Min(.1f)] private float m_SpawnOffset = .7f;
        [NonSerialized] private bool m_Started;
        public override bool CooldownStartsAtCastStart => true;
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger != SkillTriggerType.OnBattleStart || m_Started) return;
            m_Started = true;
            runtime.Owner.UseSkill(runtime);
        }
        public override bool CanExecute(SkillRuntime runtime, Unit owner, SkillTargetSet targets)
            => m_SummonData != null && owner != null && !owner.IsDead;
        public override SkillExecutionResult Execute(in SkillEffectContext context)
        {
            Unit owner = context.Owner;
            PoolManager manager = PoolManager.Instance;
            if (manager == null || m_SummonData == null) return SkillExecutionResult.NoEffect;
            Vector3 direction = owner.AI?.CurrentTarget != null
                ? owner.AI.CurrentTarget.GroundPosition - owner.GroundPosition : owner.transform.forward;
            direction.y = 0;
            if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
            if (!manager.Units.TrySpawn(m_SummonData, owner.transform.parent, owner.Team,
                    owner.GroundPosition + direction.normalized * m_SpawnOffset, true, out Unit summon))
                return SkillExecutionResult.PoolExhausted;
            BattleSimulation.NotifyUnitSummoned(owner, summon);
            owner.LogCombatEvent(SkillCombatLogUtility.GetSkillLogName(context.Runtime), summon,
                $"소환 성공 (HP {summon.CurrentHp:0.##}/{summon.MaxHp:0.##})");
            summon.NotifyBattleStarted();
            return SkillExecutionResult.Success;
        }
    }
}
#endif
