#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public struct HealContext
    {
        public UnitHandle Source;
        public Unit Target;
        public float Amount;
        public bool IsSkill;
        public bool IsReaction;
    }
}
#endif
