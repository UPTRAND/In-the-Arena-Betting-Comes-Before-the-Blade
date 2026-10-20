#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class PiercingProjectileAttackDelivery : AttackDeliveryDefinition
    {
        [SerializeField] private ProjectileData m_ProjectileData;
        [SerializeField, Min(.05f)] private float m_HalfWidth = .3f;
        public override bool IsRanged => true;
        public override bool UsesReleaseTiming => true;
        public override bool TryDeliver(Unit owner, Unit target, in ProjectileImpactPayload payload)
        {
            PoolManager manager = PoolManager.Instance;
            if (manager == null || m_ProjectileData == null || target == null) return false;
            if (!manager.Projectiles.TrySpawn(m_ProjectileData, owner.CastPosition, new UnitHandle(target), payload, out Projectile arrow))
                return false;
            Vector3 direction = target.GroundPosition - owner.GroundPosition;
            direction.y = 0;
            if (direction.sqrMagnitude < .0001f) direction = owner.transform.forward;
            arrow.ConfigurePiercing(direction, owner.CurrentAttackRange + .5f, m_HalfWidth);
            owner.LogCombatEvent("관통 샷", target,
                $"관통 투사체 발사 (경로 길이 {owner.CurrentAttackRange + .5f:0.##}, 폭 {m_HalfWidth * 2f:0.##})");
            return true;
        }
        public override void CollectProjectilePrefabs(List<GameObject> output)
        {
            if (m_ProjectileData?.Prefab != null && !output.Contains(m_ProjectileData.Prefab)) output.Add(m_ProjectileData.Prefab);
        }
        public override bool IsValid(UnityEngine.Object context) => m_ProjectileData != null && m_ProjectileData.IsValid();
    }
}
#endif
