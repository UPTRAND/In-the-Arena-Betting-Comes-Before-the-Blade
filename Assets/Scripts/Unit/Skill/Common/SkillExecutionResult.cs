#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public enum SkillExecutionResult
    {
        Success = 0,
        InvalidTarget = 1,
        NoEffect = 2,
        PoolExhausted = 3,
        Interrupted = 4
    }
}
#endif
