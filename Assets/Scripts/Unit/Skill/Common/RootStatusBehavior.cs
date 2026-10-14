#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class RootStatusBehavior : CrowdControlStatusBehavior
    {
        public override bool GrantsRoot => true;
    }
}
#endif
