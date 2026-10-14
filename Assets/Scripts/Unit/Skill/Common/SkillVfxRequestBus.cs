#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    public static class SkillVfxRequestBus
    {
        public static event Action<SkillVfxRequest> Requested;
        public static bool HasListener => Requested != null;
        public static void Request(in SkillVfxRequest request) => Requested?.Invoke(request);
    }
}
#endif
