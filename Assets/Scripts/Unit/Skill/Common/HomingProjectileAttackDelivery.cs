#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class HomingProjectileAttackDelivery : AttackDeliveryDefinition
    {
        [SerializeField] private ProjectileData m_ProjectileData;

        public ProjectileData ProjectileData => m_ProjectileData;

        public override bool IsRanged => true;

        public override bool UsesReleaseTiming => true;

#if UNITY_EDITOR
        public void ConfigureForEditor(ProjectileData projectileData)
            => m_ProjectileData = projectileData;
#endif

        public override bool TryDeliver(
            Unit owner,
            Unit target,
            in ProjectileImpactPayload payload)
        {
            if (owner == null || target == null || target.IsDead || m_ProjectileData == null)
                return false;

            PoolManager manager = PoolManager.Instance;
            return manager != null &&
                   manager.Projectiles.TrySpawn(
                       m_ProjectileData,
                       owner.CastPosition,
                       new UnitHandle(target),
                       payload,
                       out _);
        }

        public override void CollectProjectilePrefabs(List<GameObject> output)
        {
            GameObject prefab = m_ProjectileData != null ? m_ProjectileData.Prefab : null;
            if (prefab != null && output != null && !output.Contains(prefab)) output.Add(prefab);
        }

        public override bool IsValid(UnityEngine.Object context)
        {
            if (m_ProjectileData != null && m_ProjectileData.IsValid()) return true;
            Debug.LogError($"[BasicAttackData] {context.name}: 원거리 투사체 데이터가 유효하지 않습니다.", context);
            return false;
        }
    }
}
#endif
