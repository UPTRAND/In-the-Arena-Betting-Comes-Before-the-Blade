#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    public enum UnitRankStat
    {
        MaxHp, AttackPower, Defense, AttackSpeed, MoveSpeed, AttackRange, BasicAttackPower
    }

    /// <summary>Permanent stages and independently removable temporary contributions.</summary>
    public sealed class UnitStatRankState
    {
        public const int MinimumStage = -2;
        public const int MaximumStage = 2;
        private const int StatCount = 7;
        private readonly int[] m_Permanent = new int[StatCount];
        private readonly int[] m_Temporary = new int[StatCount];

        public static float Multiplier(int stage) => Mathf.Clamp(stage, MinimumStage, MaximumStage) switch
        {
            -2 => .25f, -1 => .5f, 0 => 1f, 1 => 1.5f, _ => 2f
        };

        public int GetStage(UnitRankStat stat) => Mathf.Clamp(GetRawStage(stat), MinimumStage, MaximumStage);
        public int GetRawStage(UnitRankStat stat) => m_Permanent[(int)stat] + m_Temporary[(int)stat];

        public int ChangePermanent(UnitRankStat stat, int delta)
        {
            int index = (int)stat;
            int before = m_Permanent[index];
            m_Permanent[index] = Mathf.Clamp(before + delta, MinimumStage, MaximumStage);
            return m_Permanent[index] - before;
        }

        public void AdjustTemporary(UnitRankStat stat, int delta) => m_Temporary[(int)stat] += delta;
        public void ClearPermanent() => Array.Clear(m_Permanent, 0, StatCount);
        public void Clear()
        {
            Array.Clear(m_Permanent, 0, StatCount);
            Array.Clear(m_Temporary, 0, StatCount);
        }

        public UnitStat Apply(UnitStat stat)
        {
            stat.maxHp *= Multiplier(GetStage(UnitRankStat.MaxHp));
            stat.attackPower *= Multiplier(GetStage(UnitRankStat.AttackPower));
            stat.defense *= Multiplier(GetStage(UnitRankStat.Defense));
            stat.attackSpeed *= Multiplier(GetStage(UnitRankStat.AttackSpeed));
            stat.moveSpeed *= Multiplier(GetStage(UnitRankStat.MoveSpeed));
            stat.attackRange *= Multiplier(GetStage(UnitRankStat.AttackRange));
            return stat;
        }

        public int BasicAttackStage => Mathf.Clamp(GetRawStage(UnitRankStat.AttackPower) +
            GetRawStage(UnitRankStat.BasicAttackPower), MinimumStage, MaximumStage);
    }
}
#endif
