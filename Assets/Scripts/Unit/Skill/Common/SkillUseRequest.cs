#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct SkillUseRequest
    {
        public readonly UnitHandle TargetHint;
        public readonly Vector3 GroundPosition;
        public readonly bool HasGroundPosition;

        public SkillUseRequest(Unit targetHint)
        {
            TargetHint = new UnitHandle(targetHint);
            GroundPosition = default;
            HasGroundPosition = false;
        }

        public SkillUseRequest(Vector3 groundPosition)
        {
            TargetHint = default;
            GroundPosition = groundPosition;
            HasGroundPosition = true;
        }
    }
}
#endif
