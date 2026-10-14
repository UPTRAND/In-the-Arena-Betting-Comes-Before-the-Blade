#if UNITY_6000_0_OR_NEWER
using UnityEngine;

namespace InTheArena.Unit
{
    [DisallowMultipleComponent]
    public sealed class Projectile : MonoBehaviour, IPoolLifecycle
    {
        private const float DefaultHitDistance = 0.25f;

        [SerializeField] private Animator m_Animator;

        private UnitHandle m_Target;
        private ProjectileImpactPayload m_Payload;
        private float m_Speed;
        private float m_HitDistance;
        private float m_RemainingLifetime;
        private float m_ImpactPresentationRemaining;
        private float m_OrientationAngleOffset;
        private ProjectileOrientationMode m_OrientationMode;
        private ProjectileSimulationState m_State;
        private Transform m_CameraTransform;

        private Vector3 m_LogicalPosition;
        private Vector3 m_PreviousPosition;
        private bool m_IsPiercing;
        private Vector3 m_PiercingDirection;
        private float m_PiercingRemaining;
        private float m_PiercingHalfWidth;
        private int m_PiercingHitCount;
        private readonly UnitHandle[] m_PiercingHits = new UnitHandle[UnitSpatialIndex.MaxUnits];
        private readonly Unit[] m_PiercingCandidates = new Unit[UnitSpatialIndex.MaxUnits];

        internal void ConfigurePiercing(Vector3 direction, float distance, float halfWidth)
        {
            direction.y = 0f;
            m_IsPiercing = true;
            m_PiercingDirection = direction.normalized;
            m_PiercingRemaining = Mathf.Max(.1f, distance);
            m_PiercingHalfWidth = Mathf.Max(.05f, halfWidth);
            m_PiercingHitCount = 0;
            ApplyOrientation(m_PiercingDirection);
        }

        private void Awake()
        {
            if (m_Animator == null) m_Animator = GetComponentInChildren<Animator>(true);
        }

        internal void Initialize(
            UnitHandle target,
            in ProjectileImpactPayload payload,
            ProjectileData data)
        {
            m_LogicalPosition = transform.position;
            m_PreviousPosition = m_LogicalPosition;
            m_Target = target;
            m_Payload = payload;
            m_Speed = data != null ? data.Speed : 20f;
            m_HitDistance = data != null ? data.HitDistance : DefaultHitDistance;
            m_RemainingLifetime = data != null ? data.Lifetime : 5f;
            m_OrientationMode = data != null
                ? data.OrientationMode
                : ProjectileOrientationMode.FullBillboard;
            m_OrientationAngleOffset = data != null ? data.OrientationAngleOffset : 0f;
            m_ImpactPresentationRemaining = 0f;
            m_State = ProjectileSimulationState.Flying;
            UnityEngine.Camera mainCamera = UnityEngine.Camera.main;
            m_CameraTransform = mainCamera != null ? mainCamera.transform : null;

            if (data != null) TryPlayAnimatorState(data.FlightStateName);
            Unit targetUnit = target.Unit;
            if (targetUnit != null)
                ApplyOrientation(targetUnit.HitPosition - transform.position);
        }

        internal void ApplySpawnScale(Vector3 scale)
        {
            transform.localScale = scale;
        }

        internal void Initialize(
            UnitHandle target,
            in ProjectileImpactPayload payload,
            float speed,
            float lifetime)
        {
            m_LogicalPosition = transform.position;
            m_PreviousPosition = m_LogicalPosition;
            m_Target = target;
            m_Payload = payload;
            m_Speed = Mathf.Max(0.1f, speed);
            m_HitDistance = DefaultHitDistance;
            m_RemainingLifetime = Mathf.Max(0.1f, lifetime);
            m_OrientationMode = ProjectileOrientationMode.FullBillboard;
            m_OrientationAngleOffset = 0f;
            m_ImpactPresentationRemaining = 0f;
            m_State = ProjectileSimulationState.Flying;
            UnityEngine.Camera mainCamera = UnityEngine.Camera.main;
            m_CameraTransform = mainCamera != null ? mainCamera.transform : null;

            Unit targetUnit = target.Unit;
            if (targetUnit != null)
                ApplyOrientation(targetUnit.HitPosition - transform.position);
        }

        internal bool SimulationFrame(float deltaTime, ProjectileData data)
        {
            m_PreviousPosition = m_LogicalPosition;
            if (m_IsPiercing && m_State == ProjectileSimulationState.Flying)
                return SimulatePiercing(deltaTime);
            if (m_State == ProjectileSimulationState.ImpactPresentation)
            {
                m_ImpactPresentationRemaining -= deltaTime;
                return m_ImpactPresentationRemaining > 0f;
            }

            if (m_State != ProjectileSimulationState.Flying) return false;

            Unit target = m_Target.Unit;
            if (target == null || target.IsDead) return false;

            m_RemainingLifetime -= deltaTime;
            if (m_RemainingLifetime <= 0f) return false;

            Vector3 destination = target.HitPosition;
            Vector3 offset = destination - m_LogicalPosition;
            float distanceSqr = offset.sqrMagnitude;
            float step = m_Speed * deltaTime;
            float arrivalDistance = Mathf.Max(m_HitDistance, step);
            if (distanceSqr <= arrivalDistance * arrivalDistance)
            {
                transform.position = destination;
                m_LogicalPosition = destination;
                m_PreviousPosition = destination;
                if (m_Payload.IsMiss) return false;
                m_Payload.Apply(target, destination);
                return BeginImpactPresentation(data);
            }

            float distance = Mathf.Sqrt(distanceSqr);
            Vector3 direction = offset / distance;
            m_LogicalPosition += direction * step;
            ApplyOrientation(direction);
            return true;
        }

        private bool SimulatePiercing(float deltaTime)
        {
            m_RemainingLifetime -= deltaTime;
            if (m_RemainingLifetime <= 0f) return false;
            float step = Mathf.Min(m_PiercingRemaining, m_Speed * deltaTime);
            Vector3 start = m_LogicalPosition;
            Vector3 end = start + m_PiercingDirection * step;
            if (!m_Payload.IsMiss)
            {
                int count = UnitRegistry.CollectEnemiesInRadius(m_Payload.SourceTeam,
                    (start + end) * .5f, step * .5f + m_PiercingHalfWidth, m_PiercingCandidates);
                for (int i = 0; i < count; i++)
                {
                    Unit target = m_PiercingCandidates[i];
                    m_PiercingCandidates[i] = null;
                    if (target == null || target.IsDead || HasPierced(target)) continue;
                    Vector3 offset = target.GroundPosition - start;
                    offset.y = 0;
                    float along = Mathf.Clamp(Vector3.Dot(offset, m_PiercingDirection), 0, step);
                    if ((offset - m_PiercingDirection * along).sqrMagnitude > m_PiercingHalfWidth * m_PiercingHalfWidth) continue;
                    if (m_PiercingHitCount >= m_PiercingHits.Length) continue;
                    m_PiercingHits[m_PiercingHitCount++] = new UnitHandle(target);
                    m_Payload.Apply(target, target.HitPosition);
                }
            }
            m_LogicalPosition = end;
            m_PiercingRemaining -= step;
            return m_PiercingRemaining > .0001f;
        }

        private bool HasPierced(Unit target)
        {
            for (int i = 0; i < m_PiercingHitCount; i++)
                if (m_PiercingHits[i].Unit == target) return true;
            return false;
        }

        private bool BeginImpactPresentation(ProjectileData data)
        {
            string stateName = data != null ? data.ImpactStateName : null;
            float duration = data != null ? data.ImpactPresentationDuration : 0f;
            if (duration <= 0f || !TryPlayAnimatorState(stateName)) return false;

            m_State = ProjectileSimulationState.ImpactPresentation;
            m_ImpactPresentationRemaining = duration;
            return true;
        }

        private void ApplyOrientation(Vector3 velocity)
        {
            if (m_OrientationMode == ProjectileOrientationMode.Fixed) return;

            if (m_CameraTransform == null)
            {
                UnityEngine.Camera mainCamera = UnityEngine.Camera.main;
                m_CameraTransform = mainCamera != null ? mainCamera.transform : null;
            }

            if (m_CameraTransform == null)
            {
                if (velocity.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                return;
            }

            Quaternion cameraRotation = m_CameraTransform.rotation;
            if (m_OrientationMode == ProjectileOrientationMode.FullBillboard ||
                velocity.sqrMagnitude <= 0.0001f)
            {
                transform.rotation = cameraRotation;
                return;
            }

            Vector3 direction = velocity.normalized;
            float horizontal = Vector3.Dot(direction, m_CameraTransform.right);
            float vertical = Vector3.Dot(direction, m_CameraTransform.up);
            float angle = Mathf.Atan2(vertical, horizontal) * Mathf.Rad2Deg + m_OrientationAngleOffset;
            transform.rotation = cameraRotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }

        private bool TryPlayAnimatorState(string stateName)
        {
            if (m_Animator == null || string.IsNullOrWhiteSpace(stateName)) return false;
            int shortHash = Animator.StringToHash(stateName);
            int fullHash = Animator.StringToHash($"Base Layer.{stateName}");
            int stateHash;
            if (m_Animator.HasState(0, shortHash)) stateHash = shortHash;
            else if (m_Animator.HasState(0, fullHash)) stateHash = fullHash;
            else return false;
            m_Animator.Play(stateHash, 0, 0f);
            return true;
        }

        public void OnPoolRent(in PoolSpawnContext context)
        {
            m_LogicalPosition = context.Position;
            m_PreviousPosition = context.Position;
            if (m_Animator == null) m_Animator = GetComponentInChildren<Animator>(true);
        }

        public void OnPoolReturn()
        {
            m_IsPiercing = false;
            m_PiercingHitCount = 0;
            System.Array.Clear(m_PiercingHits, 0, m_PiercingHits.Length);
            System.Array.Clear(m_PiercingCandidates, 0, m_PiercingCandidates.Length);
            m_Target = default;
            m_Payload = default;
            m_Speed = 0f;
            m_HitDistance = 0f;
            m_RemainingLifetime = 0f;
            m_ImpactPresentationRemaining = 0f;
            m_OrientationAngleOffset = 0f;
            m_OrientationMode = ProjectileOrientationMode.Fixed;
            m_State = ProjectileSimulationState.Inactive;
            m_CameraTransform = null;
        }

        /// <summary>충돌 판정 위치와 분리하여 렌더 프레임마다 비행 위치를 보간합니다.</summary>
        internal void Present(float interpolation)
        {
            transform.position = Vector3.Lerp(m_PreviousPosition, m_LogicalPosition, Mathf.Clamp01(interpolation));
        }
    }
}
#endif
