#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    internal static class SkillVfxUtility
    {
        public static bool TryRequest(
            GameObject prefab,
            SkillVfxSpawnPosition positionMode,
            Vector3 offset,
            Unit owner,
            SkillTargetSet targets,
            Unit target,
            Vector3 fallbackPosition,
            float scale = 1f,
            float duration = 0f, bool? followTarget = null, bool? stopOnTargetDeath = null)
        {
            if (prefab == null || !SkillVfxRequestBus.HasListener || owner == null)
                return false;

            Unit requestTarget = ResolveRequestTarget(positionMode, owner, target);
            Vector3 position = ResolvePosition(positionMode, owner, targets, target, fallbackPosition) + offset;
            bool defaultFollow = positionMode != SkillVfxSpawnPosition.GroundPosition;
            var request = new SkillVfxRequest(prefab, position, owner, requestTarget, scale, duration,
                followTarget ?? defaultFollow, stopOnTargetDeath ?? defaultFollow);
            SkillVfxRequestBus.Request(in request);
            return true;
        }

        private static Unit ResolveRequestTarget(
            SkillVfxSpawnPosition positionMode,
            Unit owner,
            Unit target)
        {
            switch (positionMode)
            {
                case SkillVfxSpawnPosition.CasterCastAnchor:
                case SkillVfxSpawnPosition.CasterGround:
                    return owner;
                default:
                    return target;
            }
        }

        private static Vector3 ResolvePosition(
            SkillVfxSpawnPosition positionMode,
            Unit owner,
            SkillTargetSet targets,
            Unit target,
            Vector3 fallbackPosition)
        {
            switch (positionMode)
            {
                case SkillVfxSpawnPosition.TargetGround:
                    return target != null ? target.GroundPosition : fallbackPosition;
                case SkillVfxSpawnPosition.CasterCastAnchor:
                    return owner.CastPosition;
                case SkillVfxSpawnPosition.CasterGround:
                    return owner.GroundPosition;
                case SkillVfxSpawnPosition.GroundPosition:
                    return targets != null && targets.HasGroundPosition ? targets.GroundPosition : fallbackPosition;
                case SkillVfxSpawnPosition.TargetHitAnchor:
                default:
                    return target != null ? target.HitPosition : fallbackPosition;
            }
        }
    }
}
#endif
