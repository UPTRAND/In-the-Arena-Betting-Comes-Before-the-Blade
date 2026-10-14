#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>시전 시작 때 선택한 방향으로 전방 범위를 재검사합니다.</summary>
    [Serializable]
    public sealed class ForwardAreaSkillTargeting : SkillTargetingDefinition
    {
        [SerializeField, Min(.1f)] private float m_HalfWidth = .9f;
        public override bool TryResolve(Unit owner, SkillData data, in SkillUseRequest request, SkillTargetSet result)
        {
            if (owner == null) return false;
            Unit target = request.TargetHint.Unit;
            if (target == null || target.IsDead || target.Team == owner.Team)
                target = UnitRegistry.FindBestTarget(owner, TargetPriorityType.Nearest, data.Range);
            if (target == null) return false;
            Vector3 direction = target.GroundPosition - owner.GroundPosition;
            direction.y = 0;
            if (direction.sqrMagnitude < .0001f) direction = owner.transform.forward;
            result.SetGroundPosition(owner.GroundPosition + direction.normalized * data.Range);
            Collect(owner, data, result);
            return result.Count > 0;
        }

        public override bool Revalidate(Unit owner, SkillData data, SkillTargetSet targets)
        {
            if (owner == null || owner.IsDead || targets == null || !targets.HasGroundPosition) return false;
            Vector3 aim = targets.GroundPosition;
            targets.Clear();
            targets.SetGroundPosition(aim);
            Collect(owner, data, targets);
            return targets.Count > 0;
        }

        private void Collect(Unit owner, SkillData data, SkillTargetSet targets)
        {
            Vector3 forward = targets.GroundPosition - owner.GroundPosition;
            forward.y = 0;
            if (forward.sqrMagnitude < .0001f) return;
            forward.Normalize();
            IReadOnlyList<Unit> enemies = owner.Team == 0 ? UnitRegistry.BlueTeam : UnitRegistry.RedTeam;
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit target = enemies[i];
                if (target == null || target.IsDead || !target.gameObject.activeInHierarchy) continue;
                Vector3 delta = target.GroundPosition - owner.GroundPosition;
                delta.y = 0;
                float along = Vector3.Dot(delta, forward);
                if (along < 0 || delta.sqrMagnitude > data.Range * data.Range) continue;
                if ((delta - forward * along).sqrMagnitude <= m_HalfWidth * m_HalfWidth) targets.Add(target);
            }
        }
    }
}
#endif
