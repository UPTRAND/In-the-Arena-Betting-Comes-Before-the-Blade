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
            runtime.Owner.OnShieldAbsorbCallback(blocked);
        }
    }
}
#endif
