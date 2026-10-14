#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SingleUnitSkillTargeting : SkillTargetingDefinition
    {
        [Tooltip("시전 완료 시 기존 대상이 유효하지 않으면 조건에 맞는 새 대상을 선택합니다.")]
        [SerializeField] private bool m_ReacquireOnTargetLost;
        [SerializeField] private SkillTargetRelation m_Relation = SkillTargetRelation.Enemy;
        [SerializeField] private TargetPriorityType m_Priority = TargetPriorityType.Nearest;
        [SerializeField] private bool m_IncludeSelf = true;

        public override bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result)
        {
            Unit hint = request.TargetHint.Unit;
            if (IsCandidate(owner, hint, data.Range)) return result.Add(hint);

            Unit best = FindBest(owner, data.Range);
            return best != null && result.Add(best);
        }

        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
        {
            Unit target = targets != null && targets.Count == 1 ? targets[0].Unit : null;
            if (IsCandidate(owner, target, data.Range))
            {
                return true;
            }
            if (!m_ReacquireOnTargetLost || targets == null)
            {
                return false;
            }

            targets.Clear();
            Unit replacement = FindBest(owner, data.Range);
            return replacement != null && targets.Add(replacement);
        }

        /// <summary>양 팀의 후보를 관계 조건에 맞춰 비교하고 우선 대상 하나를 고릅니다.</summary>
        private Unit FindBest(Unit owner, float range)
        {
            if (owner == null)
            {
                return null;
            }

            if (m_Relation == SkillTargetRelation.Enemy)
            {
                return UnitRegistry.FindBestTarget(owner, m_Priority, range);
            }

            Unit best = null;
            float bestScore = float.MaxValue;
            FindBestInTeam(owner, range, UnitRegistry.RedTeam, ref best, ref bestScore);
            FindBestInTeam(owner, range, UnitRegistry.BlueTeam, ref best, ref bestScore);
            return best;
        }

        /// <summary>팀 목록에서 관계·사거리 조건을 만족하는 대상을 기존 후보와 비교합니다.</summary>
        private void FindBestInTeam(Unit owner, float range, IReadOnlyList<Unit> candidates,
            ref Unit best, ref float bestScore)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (!IsCandidate(owner, candidate, range))
                {
                    continue;
                }

                Vector3 delta = candidate.GroundPosition - owner.GroundPosition;
                delta.y = 0f;
                float distanceSqr = delta.sqrMagnitude;
                float score = distanceSqr;
                if (m_Priority == TargetPriorityType.LowestHp)
                {
                    score = candidate.CurrentHp / Mathf.Max(1f, candidate.MaxHp) * 100000f + distanceSqr;
                }
                else if (m_Priority == TargetPriorityType.Random)
                {
                    score = UnityEngine.Random.value;
                }

                if (score >= bestScore)
                {
                    continue;
                }

                best = candidate;
                bestScore = score;
            }
        }

        private bool IsCandidate(Unit owner, Unit candidate, float range)
        {
            if (!m_IncludeSelf && candidate == owner) return false;
            return SkillTargetingUtility.MatchesRelation(owner, candidate, m_Relation) &&
                   SkillTargetingUtility.IsInRange(owner, candidate.GroundPosition, range);
        }
    }
}
#endif
