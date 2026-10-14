#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class AirborneStatusBehavior : CrowdControlStatusBehavior
    {
        [SerializeField, Min(0f)] private float m_Height = .8f;
        [SerializeField, Min(.01f)] private float m_RiseDuration = .15f;
        [SerializeField, Min(.01f)] private float m_FallDuration = .2f;

        public override bool GrantsAirborne => true;

        public override void OnTick(StatusEffectRuntime runtime, float deltaTime)
            => runtime.CustomTimer += deltaTime;

        public override float GetAirborneVisualHeight(StatusEffectRuntime runtime)
        {
            float rise = runtime.CustomTimer / Mathf.Max(.01f, m_RiseDuration);
            float fall = runtime.IsPermanent ? 1f : runtime.RemainingTime / Mathf.Max(.01f, m_FallDuration);
            return Mathf.Max(0f, m_Height) * Mathf.SmoothStep(0f, 1f, Mathf.Min(rise, fall));
        }
    }
}
#endif
