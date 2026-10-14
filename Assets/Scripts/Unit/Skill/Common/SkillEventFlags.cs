#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Flags]
    public enum SkillEventFlags
    {
        None = 0,
        Skill = 1 << 0,
        Critical = 1 << 1,
        Reaction = 1 << 2
    }
}
#endif
