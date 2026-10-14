#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public abstract class StatusEffectBehaviorDefinition
    {
        public virtual bool GrantsStun => false;
        public virtual bool GrantsSilence => false;
        public virtual bool GrantsRoot => false;
        public virtual bool GrantsAirborne => false;
        public virtual float BasicAttackMissChance => 0f;
        public virtual bool PreserveLongestDurationOnRefresh => false;
        public virtual bool ClearsOnBattleEnd => false;
        public virtual float GetAirborneVisualHeight(StatusEffectRuntime runtime) => 0f;
        public virtual void OnApply(StatusEffectRuntime runtime) { }
        public virtual void OnTick(StatusEffectRuntime runtime, float deltaTime) { }
        public virtual void OnStacksChanged(StatusEffectRuntime runtime, int previous, int current) { }
        public virtual void ModifyIncomingDamage(StatusEffectRuntime runtime, ref DamageContext context) { }
        public virtual void OnRemove(StatusEffectRuntime runtime, bool expired) { }
    }
}
#endif
