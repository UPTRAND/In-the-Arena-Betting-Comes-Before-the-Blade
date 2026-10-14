#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class BlindStatusBehavior : CrowdControlStatusBehavior
    {
        [SerializeField, Range(0f, 1f)] private float m_MissChance = 1f;
        public override float BasicAttackMissChance => Mathf.Clamp01(m_MissChance);
    }
}
#endif
