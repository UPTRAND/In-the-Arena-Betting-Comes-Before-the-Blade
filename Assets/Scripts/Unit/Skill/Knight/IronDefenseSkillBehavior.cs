#if UNITY_6000_0_OR_NEWER
using System;
namespace InTheArena.Unit
{
    [Serializable]
    public sealed class IronDefenseSkillBehavior : SkillBehaviorDefinition
    {
        public override void ModifyIncomingDamage(SkillRuntime runtime, ref DamageContext context)
        {
            if (context.Amount <= 0f) return;
            float blocked = context.Amount;
            context.Amount = 0f;
            context.ShieldAbsorbed += blocked;
            runtime.CommitPassiveSuccess();
            runtime.Owner.LogCombatEvent(SkillCombatLogUtility.GetSkillLogName(runtime), context.Source.Unit,
                $"철벽 방어 발동: 피해 {blocked:0.##} 무효화 (남은 쿨다운 {runtime.CurrentCooldown:0.##}초)");
            runtime.Owner.OnShieldAbsorbCallback(blocked);
        }
    }
}
#endif
