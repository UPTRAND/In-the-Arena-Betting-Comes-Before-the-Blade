#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public struct DamageContext
    {
        public UnitHandle Source;
        public Unit Target;
        public float Amount;
        public bool IsCritical;
        public bool IsSkill;
        public bool IsReaction;
        public bool IgnoreDefense;

        // 공용 보호막과 커스텀 흡수 효과가 누적하는 실제 흡수량입니다.
        public float ShieldAbsorbed;
    }
}
#endif
