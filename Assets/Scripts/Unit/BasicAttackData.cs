#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    [CreateAssetMenu(
        fileName = "BasicAttackData_",
        menuName = "In The Arena/Unit/Basic Attack/Basic Attack Data",
        order = 0)]
    public sealed class BasicAttackData : ScriptableObject, IProjectileImpactResolver
    {
        [Header("공격")]
        [SerializeField, Min(0f)] private float m_AttackPowerMultiplier = 1f;
        [SerializeField, Range(0f, 1f)] private float m_CriticalChance = 0.05f;
        [SerializeField, Min(0.05f)] private float m_FailureRetryDelay = 0.25f;
        [SerializeField, Min(0f)] private float m_ProjectileReleaseFrameOffset = 3f;

        [Header("전달 방식")]
        [SerializeReference, SubclassSelector] private AttackDeliveryDefinition m_Delivery =
            new ImmediateAttackDelivery();

        [Header("적중 효과")]
        [SerializeReference, SubclassSelector] private List<AttackImpactEffectDefinition> m_ImpactEffects =
            new List<AttackImpactEffectDefinition> { new PrimaryDamageAttackEffect() };

        public float AttackPowerMultiplier => Mathf.Max(0f, m_AttackPowerMultiplier);
        public float CriticalChance => Mathf.Clamp01(m_CriticalChance);
        public float FailureRetryDelay => Mathf.Max(0.05f, m_FailureRetryDelay);
        public float ProjectileReleaseFrameOffset => Mathf.Max(0f, m_ProjectileReleaseFrameOffset);
        public AttackDeliveryDefinition Delivery => m_Delivery;
        public IReadOnlyList<AttackImpactEffectDefinition> ImpactEffects => m_ImpactEffects;

        public bool TryExecute(Unit owner, Unit target)
        {
            if (owner == null || owner.IsAirborne || target == null || target.IsDead || target.Team == owner.Team ||
                m_Delivery == null)
                return false;

            bool missed = owner.RollBasicAttackMiss();
            var payload = new ProjectileImpactPayload(
                new UnitHandle(owner),
                owner.Team,
                owner.BasicAttackPower * AttackPowerMultiplier,
                !missed && UnityEngine.Random.value < CriticalChance,
                false,
                false,
                this,
                null,
                missed);
            return m_Delivery.TryDeliver(owner, target, in payload);
        }

        public bool ApplyImpact(
            in ProjectileImpactPayload payload,
            Unit primaryTarget,
            Vector3 impactPosition)
        {
            if (payload.IsMiss || primaryTarget == null || primaryTarget.IsDead ||
                m_ImpactEffects == null || m_ImpactEffects.Count == 0)
                return false;

            var context = new BasicAttackImpactContext(in payload, primaryTarget, impactPosition);
            bool applied = false;
            for (int i = 0; i < m_ImpactEffects.Count; i++)
                applied |= m_ImpactEffects[i]?.Apply(in context) == true;
            return applied;
        }

        public void CollectProjectilePrefabs(List<GameObject> output)
            => m_Delivery?.CollectProjectilePrefabs(output);

        public bool IsValid()
        {
            bool valid = true;
            if (m_Delivery == null)
            {
                Debug.LogError($"[BasicAttackData] {name}: 전달 방식이 없습니다.", this);
                valid = false;
            }
            else
            {
                valid &= m_Delivery.IsValid(this);
            }

            if (m_ImpactEffects == null || m_ImpactEffects.Count == 0)
            {
                Debug.LogError($"[BasicAttackData] {name}: 적중 효과가 없습니다.", this);
                valid = false;
            }
            else
            {
                for (int i = 0; i < m_ImpactEffects.Count; i++)
                {
                    if (m_ImpactEffects[i] == null)
                    {
                        Debug.LogError($"[BasicAttackData] {name}: 비어 있는 적중 효과가 있습니다.", this);
                        valid = false;
                    }
                    else
                    {
                        valid &= m_ImpactEffects[i].IsValid(this);
                    }
                }
            }
            return valid;
        }

#if UNITY_EDITOR
        public void ConfigureForEditor(
            float attackPowerMultiplier,
            float criticalChance,
            float failureRetryDelay,
            AttackDeliveryDefinition delivery,
            params AttackImpactEffectDefinition[] effects)
        {
            m_AttackPowerMultiplier = attackPowerMultiplier;
            m_CriticalChance = criticalChance;
            m_FailureRetryDelay = failureRetryDelay;
            m_Delivery = delivery;
            m_ImpactEffects.Clear();
            if (effects != null) m_ImpactEffects.AddRange(effects);
        }

        private void OnValidate()
        {
            m_AttackPowerMultiplier = Mathf.Max(0f, m_AttackPowerMultiplier);
            m_CriticalChance = Mathf.Clamp01(m_CriticalChance);
            m_FailureRetryDelay = Mathf.Max(0.05f, m_FailureRetryDelay);
            m_ProjectileReleaseFrameOffset = Mathf.Max(0f, m_ProjectileReleaseFrameOffset);
        }
#endif
    }
}
#endif
