#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class AreaSkillTargeting : SkillTargetingDefinition
    {
        [SerializeField] private SkillTargetRelation m_Relation = SkillTargetRelation.Enemy;
        [SerializeField, Min(0.1f)] private float m_Radius = 2f;
        [SerializeField] private bool m_CenterOnOwner;

        public override bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result)
        {
            if (owner == null) return false;
            Vector3 center = ResolveCenter(owner, data, request);
            if (!m_CenterOnOwner && !SkillTargetingUtility.IsInRange(owner, center, data.Range))
                return false;

            result.SetGroundPosition(center);
            CollectTargets(owner, center, UnitRegistry.RedTeam, result);
            CollectTargets(owner, center, UnitRegistry.BlueTeam, result);
            return result.Count > 0;
        }

        /// <summary>관계 조건에 맞는 범위 내 대상을 수집하며 Any는 양 팀 모두 검사합니다.</summary>
        private void CollectTargets(Unit owner, Vector3 center, IReadOnlyList<Unit> candidates,
            SkillTargetSet result)
        {
            float radiusSqr = m_Radius * m_Radius;
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (!SkillTargetingUtility.MatchesRelation(owner, candidate, m_Relation))
                {
                    continue;
                }

                Vector3 delta = candidate.GroundPosition - center;
                delta.y = 0f;
                if (delta.sqrMagnitude <= radiusSqr)
                {
                    result.Add(candidate);
                }
            }
        }

        /// <summary>시전 완료 시점의 위치로 범위 대상을 다시 계산합니다.</summary>
        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
        {
            if (owner == null || owner.IsDead || targets == null || !targets.HasGroundPosition)
            {
                return false;
            }

            Vector3 center = targets.GroundPosition;
            if (m_CenterOnOwner)
            {
                center = owner.GroundPosition;
            }

            if (!m_CenterOnOwner &&
                !SkillTargetingUtility.IsInRange(owner, center, data.Range))
            {
                return false;
            }

            targets.Clear();
            targets.SetGroundPosition(center);
            CollectTargets(owner, center, UnitRegistry.RedTeam, targets);
            CollectTargets(owner, center, UnitRegistry.BlueTeam, targets);
            return targets.Count > 0;
        }

        private Vector3 ResolveCenter(Unit owner, SkillData data, in SkillUseRequest request)
        {
            if (m_CenterOnOwner) return owner.GroundPosition;
            if (request.HasGroundPosition) return request.GroundPosition;
            Unit hint = request.TargetHint.Unit;
            if (hint != null) return hint.GroundPosition;
            Unit nearest = UnitRegistry.FindBestTarget(owner, TargetPriorityType.Nearest, data.Range);
            return nearest != null ? nearest.GroundPosition : owner.GroundPosition;
        }

    }
}
#endif
