#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct BasicAttackImpactContext
    {
        public readonly ProjectileImpactPayload Payload;
        public readonly Unit PrimaryTarget;
        public readonly Vector3 ImpactPosition;

        public BasicAttackImpactContext(
            in ProjectileImpactPayload payload,
            Unit primaryTarget,
            Vector3 impactPosition)
        {
            Payload = payload;
            PrimaryTarget = primaryTarget;
            ImpactPosition = impactPosition;
        }
    }
}
#endif
