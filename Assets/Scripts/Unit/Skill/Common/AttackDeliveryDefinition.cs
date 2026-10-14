#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public abstract class AttackDeliveryDefinition
    {
        /// <summary>AI가 원거리 접근 방식을 사용할지 전달 방식이 선언합니다.</summary>
        public virtual bool IsRanged => false;

        /// <summary>공격 모션의 발사 시점까지 전달을 지연할지 선언합니다.</summary>
        public virtual bool UsesReleaseTiming => false;

        public abstract bool TryDeliver(
            Unit owner,
            Unit target,
            in ProjectileImpactPayload payload);

        public virtual void CollectProjectilePrefabs(List<GameObject> output) { }
        public virtual bool IsValid(UnityEngine.Object context) => true;
    }
}
#endif
