#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class ImmediateAttackDelivery : AttackDeliveryDefinition
    {
        public override bool TryDeliver(
            Unit owner,
            Unit target,
            in ProjectileImpactPayload payload)
        {
            if (target == null || target.IsDead || target.Team == owner.Team) return false;
            payload.Apply(target, target.HitPosition);
            return true;
        }
    }
}
#endif
