#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    internal static class SkillCombatLogUtility
    {
        public static string GetSkillLogName(SkillRuntime runtime)
            => !string.IsNullOrWhiteSpace(runtime?.Data?.SkillName)
                ? runtime.Data.SkillName
                : "스킬";

        public static string GetProjectileSkillLogName(in ProjectileImpactPayload payload)
            => !string.IsNullOrWhiteSpace(payload.ActionName)
                ? payload.ActionName
                : "스킬";
    }
}
#endif
