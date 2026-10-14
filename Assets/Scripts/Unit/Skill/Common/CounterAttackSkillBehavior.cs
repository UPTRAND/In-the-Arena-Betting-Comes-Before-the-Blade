#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class CounterAttackSkillBehavior : SkillBehaviorDefinition
    {
        [SerializeField, Min(0f)] private float m_AttackPowerRatio = 0.5f;

        /// <summary>반응 피해에는 재반격하지 않고 자신을 공격한 적에게 반격합니다.</summary>
        public override void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            if (context.Trigger != SkillTriggerType.OnDamaged || context.IsReaction)
            {
                return;
            }

            Unit owner = runtime.Owner;
            Unit attacker = context.Source.Unit;
            if (owner == null || owner.IsDead || attacker == null || attacker.IsDead ||
                attacker.Team == owner.Team)
            {
                return;
            }

            var damage = new DamageContext
            {
                Source = new UnitHandle(owner),
                Target = attacker,
                Amount = owner.CurrentAttackPower * m_AttackPowerRatio,
                IsSkill = true,
                IsReaction = true
            };

            float actualDamage = attacker.ApplyDamage(in damage);
            if (actualDamage <= 0f)
            {
                runtime.DelayRetry();
                return;
            }

            runtime.CommitPassiveSuccess();
            var attackEvent = new SkillTriggerContext
            {
                Trigger = SkillTriggerType.OnAttack,
                Receiver = new UnitHandle(owner),
                Source = new UnitHandle(owner),
                Target = new UnitHandle(attacker),
                Amount = actualDamage,
                Position = attacker.GroundPosition,
                Flags = SkillEventFlags.Skill | SkillEventFlags.Reaction
            };

            BattleSimulation.EnqueueSkillEvent(in attackEvent);
        }
    }
}
#endif
