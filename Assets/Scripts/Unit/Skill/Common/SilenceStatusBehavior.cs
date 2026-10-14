#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class SilenceStatusBehavior : StatusEffectBehaviorDefinition
    {
        public override bool GrantsSilence => true;
    }
}
#endif
