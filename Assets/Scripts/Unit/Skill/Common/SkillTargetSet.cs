#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public sealed class SkillTargetSet
    {
        private const int MaximumTargets = 108;
        private readonly UnitHandle[] m_Targets = new UnitHandle[MaximumTargets];

        public int Count { get; private set; }
        public Vector3 GroundPosition { get; private set; }
        public bool HasGroundPosition { get; private set; }

        public UnitHandle this[int index] => index >= 0 && index < Count ? m_Targets[index] : default;

        public void Clear()
        {
            for (int i = 0; i < Count; i++) m_Targets[i] = default;
            Count = 0;
            GroundPosition = default;
            HasGroundPosition = false;
        }

        public bool Add(Unit unit)
        {
            if (unit == null || Count >= MaximumTargets) return false;
            for (int i = 0; i < Count; i++)
            {
                if (m_Targets[i].Unit == unit) return false;
            }

            m_Targets[Count++] = new UnitHandle(unit);
            return true;
        }

        public void SetGroundPosition(Vector3 position)
        {
            GroundPosition = position;
            HasGroundPosition = true;
        }
    }
}
#endif
