#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class AreaDamageAttackEffect : AttackImpactEffectDefinition
    {
        private static readonly Unit[] CandidateBuffer = new Unit[UnitSpatialIndex.MaxUnits];
        [SerializeField, Min(0.01f)] private float m_Radius = 1.5f;
        [SerializeField, Min(0f)] private float m_DamageMultiplier = 0.5f;
        [SerializeField] private bool m_UseDistanceFalloff = true;
        [SerializeField, Range(0f, 1f)] private float m_MinimumMultiplier = 0.5f;
        [SerializeField] private bool m_ExcludePrimaryTarget = true;

        public override bool Apply(in BasicAttackImpactContext context)
        {
            float radius = Mathf.Max(0.01f, m_Radius);
            float radiusSqr = radius * radius;
            bool applied = false;
            int candidateCount = UnitRegistry.CollectEnemiesInRadius(
                context.Payload.SourceTeam,
                context.ImpactPosition,
                radius,
                CandidateBuffer);

            for (int i = 0; i < candidateCount; i++)
            {
                Unit candidate = CandidateBuffer[i];
                CandidateBuffer[i] = null;
                if (candidate == null || candidate.IsDead ||
                    m_ExcludePrimaryTarget && candidate == context.PrimaryTarget)
                    continue;

                Vector3 delta = candidate.GroundPosition - context.ImpactPosition;
                delta.y = 0f;
                float distanceSqr = delta.sqrMagnitude;
                if (distanceSqr > radiusSqr) continue;

                float falloff = 1f;
                if (m_UseDistanceFalloff)
                {
                    float normalizedDistance = Mathf.Sqrt(distanceSqr) / radius;
                    falloff = Mathf.Lerp(1f, Mathf.Clamp01(m_MinimumMultiplier), normalizedDistance);
                }

                applied |= ApplyDamage(
                    context.Payload,
                    candidate,
                    m_DamageMultiplier * falloff) > 0f;
            }
            return applied;
        }

        public override bool IsValid(UnityEngine.Object context)
        {
            if (m_Radius > 0f) return true;
            Debug.LogError($"[BasicAttackData] {context.name}: 범위 공격 반경은 0보다 커야 합니다.", context);
            return false;
        }
    }
}
#endif
