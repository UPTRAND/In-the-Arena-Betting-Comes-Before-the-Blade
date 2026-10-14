#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct SkillVfxRequest
    {
        public readonly GameObject Prefab;
        public readonly Vector3 Position;
        public readonly UnitHandle Source;
        public readonly UnitHandle Target;
        public readonly float Scale;
        public readonly float Duration;
        public readonly bool FollowTarget;
        public readonly bool StopOnTargetDeath;

        /// <summary>생성 위치와 독립적으로 추적·대상 사망 시 종료 여부를 지정합니다.</summary>
        public SkillVfxRequest(GameObject prefab, Vector3 position, Unit source, Unit target, float scale, float duration,
            bool followTarget = true, bool stopOnTargetDeath = true)
        {
            Prefab = prefab;
            Position = position;
            Source = new UnitHandle(source);
            Target = new UnitHandle(target);
            Scale = Mathf.Max(0f, scale);
            Duration = Mathf.Max(0f, duration);
            FollowTarget = followTarget;
            StopOnTargetDeath = stopOnTargetDeath;
        }
    }
}
#endif
