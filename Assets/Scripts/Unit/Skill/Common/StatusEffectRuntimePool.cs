#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    internal static class StatusEffectRuntimePool
    {
        private static readonly Stack<StatusEffectRuntime> Pool = new Stack<StatusEffectRuntime>(256);

        public static void Prewarm(int count)
        {
            while (Pool.Count < count) Pool.Push(new StatusEffectRuntime());
        }

        public static StatusEffectRuntime Rent()
            => Pool.Count > 0 ? Pool.Pop() : new StatusEffectRuntime();

        public static void Return(StatusEffectRuntime runtime)
        {
            runtime?.RequestPoolReturn();
        }

        /// <summary>런타임이 콜백 종료를 확인한 뒤 호출하는 실제 반환 경로입니다.</summary>
        internal static void ReturnReleased(StatusEffectRuntime runtime)
        {
            Pool.Push(runtime);
        }
    }
}
#endif
