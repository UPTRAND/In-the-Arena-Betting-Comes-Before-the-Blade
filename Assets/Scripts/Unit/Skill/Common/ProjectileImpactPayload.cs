#if UNITY_6000_0_OR_NEWER
using UnityEngine;

namespace InTheArena.Unit
{
    public readonly struct ProjectileImpactPayload
    {
        public readonly UnitHandle Source;
        public readonly int SourceTeam;
        public readonly float Damage;
        public readonly bool IsCritical;
        public readonly bool IsSkill;
        public readonly bool IsReaction;
        public readonly bool IsMiss;
        public readonly string ActionName;
        private readonly IProjectileImpactResolver m_Resolver;

        public ProjectileImpactPayload(
            UnitHandle source,
            int sourceTeam,
            float damage,
            bool isCritical,
            bool isSkill,
            bool isReaction,
            IProjectileImpactResolver resolver)
            : this(source, sourceTeam, damage, isCritical, isSkill, isReaction, resolver, null)
        {
        }

        public ProjectileImpactPayload(
            UnitHandle source,
            int sourceTeam,
            float damage,
            bool isCritical,
            bool isSkill,
            bool isReaction,
            IProjectileImpactResolver resolver,
            string actionName,
            bool isMiss = false)
        {
            Source = source;
            SourceTeam = sourceTeam;
            Damage = Mathf.Max(0f, damage);
            IsCritical = isCritical;
            IsSkill = isSkill;
            IsReaction = isReaction;
            IsMiss = isMiss;
            ActionName = actionName;
            m_Resolver = resolver;
        }

        public bool Apply(Unit primaryTarget, Vector3 impactPosition)
            => !IsMiss && primaryTarget != null && !primaryTarget.IsDead && m_Resolver != null &&
               m_Resolver.ApplyImpact(in this, primaryTarget, impactPosition);
    }
}
#endif
