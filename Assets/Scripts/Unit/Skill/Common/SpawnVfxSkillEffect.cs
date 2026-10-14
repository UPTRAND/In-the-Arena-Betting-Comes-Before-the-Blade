#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SpawnVfxSkillEffect : SkillEffectDefinition
    {
        [SerializeField] private GameObject m_VfxPrefab;
        [SerializeField] private SkillVfxSpawnPosition m_Position = SkillVfxSpawnPosition.TargetHitAnchor;
        [SerializeField] private Vector3 m_Offset;
        [SerializeField, Min(0f)] private float m_Scale = 1f;
        [SerializeField, Min(0f)] private float m_Duration;
        [SerializeField] private bool m_SpawnForEachTarget = true;
        [SerializeField] private bool m_UseHitAnchor;

        public override SkillExecutionResult Apply(in SkillEffectContext context)
        {
            if (m_VfxPrefab == null || !SkillVfxRequestBus.HasListener || context.Owner == null)
                return SkillExecutionResult.NoEffect;

            SkillVfxSpawnPosition position = ResolvePositionMode();
            if (position == SkillVfxSpawnPosition.CasterCastAnchor ||
                position == SkillVfxSpawnPosition.CasterGround ||
                position == SkillVfxSpawnPosition.GroundPosition ||
                context.Targets.Count == 0)
            {
                Vector3 fallback = context.Targets.HasGroundPosition
                    ? context.Targets.GroundPosition
                    : context.Owner.HitPosition;
                return SkillVfxUtility.TryRequest(
                    m_VfxPrefab,
                    position,
                    m_Offset,
                    context.Owner,
                    context.Targets,
                    null,
                    fallback,
                    m_Scale,
                    m_Duration)
                    ? SkillExecutionResult.Success
                    : SkillExecutionResult.NoEffect;
            }

            bool requested = false;
            for (int i = 0; i < context.Targets.Count; i++)
            {
                Unit target = context.Targets[i].Unit;
                if (target == null) continue;
                requested |= SkillVfxUtility.TryRequest(
                    m_VfxPrefab,
                    position,
                    m_Offset,
                    context.Owner,
                    context.Targets,
                    target,
                    target.HitPosition,
                    m_Scale,
                    m_Duration);
                if (!m_SpawnForEachTarget) break;
            }
            return requested ? SkillExecutionResult.Success : SkillExecutionResult.NoEffect;
        }

        private SkillVfxSpawnPosition ResolvePositionMode()
        {
            if (m_Position != SkillVfxSpawnPosition.TargetHitAnchor)
                return m_Position;

            return m_UseHitAnchor
                ? SkillVfxSpawnPosition.TargetHitAnchor
                : SkillVfxSpawnPosition.TargetGround;
        }
    }
}
#endif
