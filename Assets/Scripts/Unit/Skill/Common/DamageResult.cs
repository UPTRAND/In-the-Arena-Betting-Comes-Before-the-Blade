#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>한 피해 요청으로 실제 적용된 결과입니다. 후속 반응은 이 값을 기준으로 계산합니다.</summary>
    public readonly struct DamageResult
    {
        public readonly float HpLost;
        public readonly float ShieldAbsorbed;
        public readonly bool Killed;

        /// <summary>피해 처리 완료 시 결과를 고정합니다.</summary>
        public DamageResult(float hpLost, float shieldAbsorbed, bool killed)
        {
            HpLost = hpLost;
            ShieldAbsorbed = shieldAbsorbed;
            Killed = killed;
        }
    }
}
#endif
