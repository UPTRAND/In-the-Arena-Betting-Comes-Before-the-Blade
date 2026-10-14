#if UNITY_6000_0_OR_NEWER
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>
    /// Allocation-free simulation state view. It deliberately contains no presentation references.
    /// </summary>
    public readonly struct UnitRuntime
    {
        public readonly int UnitId;
        public readonly int SpawnVersion;
        public readonly int Team;
        public readonly float Hp;
        public readonly UnitStat Stats;
        public readonly Vector3 Position;
        public readonly Vector3 Velocity;
        public readonly UnitHandle Target;
        public readonly UnitActionState ActionState;
        public readonly float BasicAttackCooldown;

        public UnitRuntime(
            int unitId,
            int spawnVersion,
            int team,
            float hp,
            in UnitStat stats,
            Vector3 position,
            Vector3 velocity,
            UnitHandle target,
            UnitActionState actionState,
            float basicAttackCooldown)
        {
            UnitId = unitId;
            SpawnVersion = spawnVersion;
            Team = team;
            Hp = hp;
            Stats = stats;
            Position = position;
            Velocity = velocity;
            Target = target;
            ActionState = actionState;
            BasicAttackCooldown = basicAttackCooldown;
        }
    }

    public enum UnitIntentType
    {
        Hold = 0,
        Move = 1,
        BasicAttack = 2,
        CastSkill = 3,
        AcquireTarget = 4
    }

    public readonly struct UnitIntent
    {
        public readonly UnitIntentType Type;
        public readonly UnitHandle Target;
        public readonly Vector3 Destination;

        public UnitIntent(UnitIntentType type, Unit target = null, Vector3 destination = default)
        {
            Type = type;
            Target = new UnitHandle(target);
            Destination = destination;
        }
    }

    public static class DecisionSystem
    {
        /// <summary>스킬 자체의 사거리와 조건을 먼저 확인한 뒤 기본 공격 또는 이동을 선택합니다.</summary>
        public static UnitIntent Decide(Unit owner, Unit target, float attackRangeRatio)
        {
            if (owner == null || owner.IsDead || owner.IsStunned || owner.IsAirborne)
            {
                return new UnitIntent(UnitIntentType.Hold);
            }

            if (owner.IsAttacking || owner.IsCastingSkill)
            {
                return new UnitIntent(UnitIntentType.Hold, target);
            }

            var request = new SkillUseRequest(target);
            if (owner.CanUseSkill(request))
            {
                return new UnitIntent(UnitIntentType.CastSkill, target);
            }

            // Support units without basic attacks still evaluate their skills above.
            if (owner.UnitData != null && !owner.UnitData.BasicAttackEnabled)
            {
                return new UnitIntent(UnitIntentType.Hold, target);
            }

            if (target == null || target.IsDead || !target.gameObject.activeInHierarchy)
            {
                return new UnitIntent(UnitIntentType.AcquireTarget);
            }

            Vector3 delta = target.GroundPosition - owner.GroundPosition;
            delta.y = 0f;
            bool ranged = owner.CurrentBasicAttackData?.Delivery?.IsRanged == true;
            float configuredStopRange =
                owner.CurrentAttackRange * Mathf.Clamp01(attackRangeRatio);
            float attackRange = owner.CurrentAttackRange;
            if (!ranged)
            {
                attackRange = Mathf.Max(
                    configuredStopRange,
                    EngagementSlotSystem.GetContactDistance(owner, target) +
                    EngagementSlotSystem.ArrivalTolerance +
                    EngagementSlotSystem.DistanceEpsilon);
            }

            if (delta.sqrMagnitude > attackRange * attackRange)
            {
                if (owner.IsRooted) return new UnitIntent(UnitIntentType.Hold, target);
                Vector3 destination;
                if (ranged)
                {
                    destination = CalculateRangedApproachPosition(owner, target, configuredStopRange);
                }
                else
                {
                    destination = UnitRegistry.GetEngagementPosition(owner, target);
                }

                return new UnitIntent(
                    UnitIntentType.Move,
                    target,
                    destination);
            }

            return new UnitIntent(UnitIntentType.BasicAttack, target);
        }

        private static Vector3 CalculateRangedApproachPosition(
            Unit owner,
            Unit target,
            float desiredDistance)
        {
            Vector3 fromTarget = owner.GroundPosition - target.GroundPosition;
            fromTarget.y = 0f;
            if (fromTarget.sqrMagnitude <= 0.0001f)
                fromTarget = owner.transform.position - target.transform.position;
            fromTarget.y = 0f;
            if (fromTarget.sqrMagnitude <= 0.0001f)
                fromTarget = -target.transform.forward;
            fromTarget.y = 0f;

            Vector3 direction = fromTarget.sqrMagnitude > 0.0001f
                ? fromTarget.normalized
                : Vector3.back;
            float distance = Mathf.Max(
                desiredDistance,
                EngagementSlotSystem.GetContactDistance(owner, target) +
                EngagementSlotSystem.ArrivalTolerance +
                EngagementSlotSystem.DistanceEpsilon);
            return target.GroundPosition + direction * distance;
        }
    }
}
#endif
