#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct UnitHandle
    {
        private readonly Unit m_Unit;
        private readonly int m_SpawnVersion;

        public UnitHandle(Unit unit)
        {
            m_Unit = unit;
            m_SpawnVersion = unit != null ? unit.SpawnVersion : 0;
        }

        public Unit Unit => IsValid ? m_Unit : null;
        public int SpawnVersion => m_SpawnVersion;
        public bool IsValid => m_Unit != null && m_Unit.SpawnVersion == m_SpawnVersion;
        public bool IsAlive => IsValid && !m_Unit.IsDead && m_Unit.gameObject.activeInHierarchy;
    }
}
#endif
