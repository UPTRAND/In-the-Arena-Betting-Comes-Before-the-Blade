#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SpawnProjectileSkillEffect : SkillEffectDefinition, IProjectileImpactResolver
    {
        [SerializeField] private ProjectileData m_ProjectileData;
        [SerializeField] private GameObject m_ProjectilePrefab;
        [SerializeField, Min(0.1f)] private float m_Speed = 20f;
        [SerializeField, Min(0.1f)] private float m_Lifetime = 5f;
        [SerializeField, Min(0f)] private float m_BaseDamage = 10f;
        [SerializeField, Min(0f)] private float m_AttackPowerRatio = 0.5f;
        [SerializeField, Min(0f)] private float m_ExplosionRadius;
        [SerializeField, Range(0f, 1f)] private float m_CriticalChance = 0.1f;
        [SerializeField] private StatusEffectData m_ImpactStatus;
        [SerializeField] private GameObject m_ImpactVfxPrefab;
        [SerializeField] private Vector3 m_ImpactVfxOffset;
        [SerializeField, Min(0f)] private float m_ImpactVfxScale = 1f;
        [SerializeField, Min(0f)] private float m_ImpactVfxDuration;

        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            Unit target = context.Targets.Count > 0 ? context.Targets[0].Unit : null;
            GameObject projectilePrefab = m_ProjectileData != null
                ? m_ProjectileData.Prefab
                : m_ProjectilePrefab;
            if (projectilePrefab == null || target == null || target.IsDead)
                return SkillExecutionResult.InvalidTarget;

            var payload = new ProjectileImpactPayload(
                new UnitHandle(context.Owner),
                context.Owner.Team,
                m_BaseDamage + context.Owner.CurrentAttackPower * m_AttackPowerRatio,
                UnityEngine.Random.value < m_CriticalChance,
                true,
                context.IsReaction,
                this,
                SkillCombatLogUtility.GetSkillLogName(context.Runtime));

            ProjectilePoolService projectiles = PoolManager.Require().Projectiles;
            bool spawned = m_ProjectileData != null
                ? projectiles.TrySpawn(
                    m_ProjectileData,
                    context.Owner.CastPosition,
                    new UnitHandle(target),
                    payload,
                    out _)
                : projectiles.TrySpawn(
                    projectilePrefab,
                    context.Owner.CastPosition,
                    new UnitHandle(target),
                    payload,
                    m_Speed,
                    m_Lifetime,
                    out _);
            if (!spawned)
                return SkillExecutionResult.PoolExhausted;

            return SkillExecutionResult.Success;
        }

        public bool ApplyImpact(
            in ProjectileImpactPayload payload,
            Unit primaryTarget,
            Vector3 impactPosition)
        {
            if (primaryTarget == null || primaryTarget.IsDead) return false;
            SkillVfxUtility.TryRequest(
                m_ImpactVfxPrefab,
                SkillVfxSpawnPosition.GroundPosition,
                m_ImpactVfxOffset,
                payload.Source.Unit,
                null,
                primaryTarget,
                impactPosition,
                m_ImpactVfxScale,
                m_ImpactVfxDuration);
            if (m_ExplosionRadius <= 0f)
                return ApplyTo(in payload, primaryTarget, 1f);

            bool applied = false;
            using (UnityEngine.Pool.ListPool<UnitHandle>.Get(out var targets))
            {
                UnitRegistry.CaptureEnemiesInRadius(payload.SourceTeam, impactPosition, m_ExplosionRadius, targets);
                for (int i = 0; i < targets.Count; i++)
                {
                    Unit candidate = targets[i].Unit;
                    if (candidate != null && !candidate.IsDead)
                    {
                        applied |= ApplyTo(in payload, candidate, 1f);
                    }
                }
            }
            return applied;
        }

        private bool ApplyTo(
            in ProjectileImpactPayload payload,
            Unit target,
            float multiplier)
        {
            var damage = new DamageContext
            {
                Source = payload.Source,
                Target = target,
                Amount = payload.Damage * multiplier,
                IsCritical = payload.IsCritical,
                IsSkill = true,
                IsReaction = payload.IsReaction
            };
            float actualDamage = target.ApplyDamage(in damage);
            bool applied = actualDamage > 0f;
            if (applied && payload.IsSkill)
            {
                Unit source = payload.Source.Unit;
                source?.LogCombatAction(
                    SkillCombatLogUtility.GetProjectileSkillLogName(in payload),
                    target,
                    actualDamage,
                    "피해");
            }
            if (m_ImpactStatus != null && !target.IsDead)
                applied |= target.ApplyStatusEffect(m_ImpactStatus, payload.Source.Unit) != null;
            return applied;
        }

        public override void CollectProjectilePrefabs(List<GameObject> output)
        {
            GameObject prefab = m_ProjectileData != null ? m_ProjectileData.Prefab : m_ProjectilePrefab;
            if (prefab != null && output != null && !output.Contains(prefab)) output.Add(prefab);
        }
    }
}
#endif
