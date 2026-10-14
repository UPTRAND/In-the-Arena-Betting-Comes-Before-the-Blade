#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [Serializable]
    public sealed class HunterWeaponSwitchSkillBehavior : SkillBehaviorDefinition
    {
        [Header("무기")]
        [SerializeField] private BasicAttackData m_BowAttackData;
        [SerializeField] private BasicAttackData m_DaggerAttackData;

        [Header("전환 거리")]
        [SerializeField, Min(0f)] private float m_SwitchToDaggerDistance = 1.2f;
        [SerializeField, Min(0f)] private float m_SwitchToBowDistance = 1.6f;

        [Header("활 능력치")]
        [SerializeField, Min(0f)] private float m_BowAttackPower = 13f;
        [SerializeField, Min(0.01f)] private float m_BowAttackSpeed = 0.5f;
        [SerializeField, Min(0f)] private float m_BowAttackRange = 2.5f;

        [Header("단검 능력치")]
        [SerializeField, Min(0f)] private float m_DaggerAttackPower = 8f;
        [SerializeField, Min(0.01f)] private float m_DaggerAttackSpeed = 1.6f;
        [SerializeField, Min(0f)] private float m_DaggerAttackRange = 1f;

        [NonSerialized] private bool m_UsingDagger;
        [NonSerialized] private bool m_HasLoggedMode;
        [NonSerialized] private bool m_BlockDaggerUntilBowDistance;

        /// <summary>이동 여부와 대상 거리의 이력에 따라 활 또는 단검을 선택합니다.</summary>
        public override void Tick(SkillRuntime runtime, float deltaTime)
        {
            Unit owner = runtime.Owner;
            if (owner == null || owner.IsDead)
            {
                return;
            }

            Unit target = owner.AI?.CurrentTarget;
            if (target == null || target.IsDead || target.Team == owner.Team ||
                !target.gameObject.activeInHierarchy)
            {
                EquipBow(owner);
                return;
            }

            Vector3 delta = target.GroundPosition - owner.GroundPosition;
            delta.y = 0f;
            float distance = delta.magnitude;

            if (m_UsingDagger)
            {
                if (distance >= m_SwitchToBowDistance)
                {
                    m_BlockDaggerUntilBowDistance = false;
                    EquipBow(owner);
                }
            }
            else if (!owner.IsMoving && distance <= m_SwitchToDaggerDistance)
            {
                if (m_BlockDaggerUntilBowDistance)
                {
                    EquipBow(owner);
                }
                else
                {
                    EquipDagger(owner);
                }
            }
            else
            {
                if (owner.IsMoving && distance <= m_SwitchToDaggerDistance)
                {
                    m_BlockDaggerUntilBowDistance = true;
                }
                else if (distance >= m_SwitchToBowDistance)
                {
                    m_BlockDaggerUntilBowDistance = false;
                }

                EquipBow(owner);
            }
        }

        /// <summary>활·단검에서 사용하는 투사체를 공통 풀 준비 단계에 등록합니다.</summary>
        public override void CollectProjectilePrefabs(List<GameObject> output)
        {
            m_BowAttackData?.CollectProjectilePrefabs(output);
            m_DaggerAttackData?.CollectProjectilePrefabs(output);
        }

        /// <summary>활 모드 진입 시에만 능력치와 표시를 변경합니다.</summary>
        private void EquipBow(Unit owner)
        {
            bool alreadyEquipped = !m_UsingDagger && owner.CurrentBasicAttackData == m_BowAttackData;
            if (alreadyEquipped && m_HasLoggedMode)
            {
                return;
            }

            m_UsingDagger = false;
            if (!alreadyEquipped)
            {
                owner.SetWeaponOverride(
                    m_BowAttackData,
                    m_BowAttackPower,
                    m_BowAttackSpeed,
                    m_BowAttackRange);
            }

            owner.LogHunterModeChange("원거리");
            m_HasLoggedMode = true;
        }

        /// <summary>단검 모드 진입 시에만 능력치와 표시를 변경합니다.</summary>
        private void EquipDagger(Unit owner)
        {
            bool alreadyEquipped = m_UsingDagger && owner.CurrentBasicAttackData == m_DaggerAttackData;
            if (alreadyEquipped && m_HasLoggedMode)
            {
                return;
            }

            m_UsingDagger = true;
            if (!alreadyEquipped)
            {
                owner.SetWeaponOverride(
                    m_DaggerAttackData,
                    m_DaggerAttackPower,
                    m_DaggerAttackSpeed,
                    m_DaggerAttackRange);
            }

            owner.LogHunterModeChange("근접");
            m_HasLoggedMode = true;
        }
    }
}
#endif
