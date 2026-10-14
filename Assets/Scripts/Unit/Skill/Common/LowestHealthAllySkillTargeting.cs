#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class LowestHealthAllySkillTargeting : SkillTargetingDefinition
    {
        [SerializeField] private bool m_IncludeSelf = true;
        [SerializeField, Range(0f, 1f)] private float m_MaxHealthRatio = 0.99f;

        public override bool TryResolve(
            Unit owner,
            SkillData data,
            in SkillUseRequest request,
            SkillTargetSet result)
        {
            if (owner == null) return false;
            IReadOnlyList<Unit> allies = owner.Team == 0 ? UnitRegistry.RedTeam : UnitRegistry.BlueTeam;
            Unit best = null;
            float bestRatio = Mathf.Clamp01(m_MaxHealthRatio);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < allies.Count; i++)
            {
                Unit candidate = allies[i];
                if (candidate == null || candidate.IsDead || (!m_IncludeSelf && candidate == owner) ||
                    !candidate.gameObject.activeInHierarchy ||
                    !SkillTargetingUtility.IsInRange(owner, candidate.GroundPosition, data.Range))
                    continue;

                float ratio = candidate.CurrentHp / Mathf.Max(1f, candidate.MaxHp);
                if (ratio > bestRatio) continue;
                Vector3 delta = candidate.GroundPosition - owner.GroundPosition;
                delta.y = 0f;
                float distance = delta.sqrMagnitude;
                if (ratio > bestRatio - 0.0001f && distance >= bestDistance) continue;
                best = candidate;
                bestRatio = ratio;
                bestDistance = distance;
            }
            return best != null && result.Add(best);
        }

        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
        {
            Unit target = targets != null && targets.Count == 1 ? targets[0].Unit : null;
            return target != null && !target.IsDead && target.Team == owner.Team &&
                   target.CurrentHp < target.MaxHp &&
                   SkillTargetingUtility.IsInRange(owner, target.GroundPosition, data.Range);
        }
    }
}
#endif
