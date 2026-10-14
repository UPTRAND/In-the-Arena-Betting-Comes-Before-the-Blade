#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public struct SkillTriggerContext
    {
        public SkillTriggerType Trigger;
        public UnitHandle Receiver;
        public UnitHandle Source;
        public UnitHandle Target;
        public float Amount;
        public Vector3 Position;
        public SkillEventFlags Flags;

        public bool IsReaction => (Flags & SkillEventFlags.Reaction) != 0;
    }
}
#endif
