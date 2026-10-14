#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    internal static class SkillTargetingUtility
    {
        public static bool IsInRange(Unit owner, Vector3 position, float range)
        {
            if (owner == null) return false;
            if (range <= 0f) return true;
            Vector3 delta = position - owner.GroundPosition;
            delta.y = 0f;
            return delta.sqrMagnitude <= range * range;
        }

        public static bool MatchesRelation(Unit owner, Unit candidate, SkillTargetRelation relation)
        {
            if (owner == null || candidate == null || candidate.IsDead ||
                !candidate.gameObject.activeInHierarchy)
                return false;

            return relation == SkillTargetRelation.Any ||
                   relation == SkillTargetRelation.Enemy && owner.Team != candidate.Team ||
                   relation == SkillTargetRelation.Ally && owner.Team == candidate.Team;
        }
    }
}
#endif
