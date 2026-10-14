#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class RequireMissingHealthSkillBehavior : SkillBehaviorDefinition
    {
        /// <summary>살아 있는 소유자의 체력이 부족할 때만 시전과 효과 실행을 허용합니다.</summary>
        public override bool CanExecute(
            SkillRuntime runtime,
            Unit owner,
            SkillTargetSet targets)
        {
            if (owner == null || owner.IsDead)
            {
                return false;
            }

            // 회복은 기존 Effect에 맡기고, 풀피에서 불필요한 시전만 차단합니다.
            return owner.CurrentHp < owner.MaxHp;
        }
    }
}
#endif
