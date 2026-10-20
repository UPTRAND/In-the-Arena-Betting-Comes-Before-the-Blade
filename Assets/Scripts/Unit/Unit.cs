#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using InTheArena.UI;
using InTheArena.Battlefield;

namespace InTheArena.Unit
{
    /// <summary>
    /// 유닛의 최상위 공개 컴포넌트이자 런타임 상태 소유자입니다.
    /// 개별 Update 없이 BattleSimulation이 AI, 스킬, 상태효과, 이동을 일괄 갱신합니다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class Unit : MonoBehaviour, IPoolLifecycle
    {
        private const string RedTeamTag = "RedTeam";
        private const string BlueTeamTag = "BlueTeam";
        private const float MinimumAttackAnimationLock = 0.3f;
        private const float ProjectileReleaseFrameOffset = 3f;
        private const float DefaultAnimationFrameRate = 12f;
        private const float DefaultCastHeight = 0.75f;
        private const float DefaultHitHeight = 0.5f;

        public event Action<float, float> OnHpChanged;
        public event Action<float, Unit, bool> OnDamaged;
        public event Action<float, Unit> OnHealed;
        public event Action<Unit> OnDied;
        public event Action<SkillRuntime> OnSkillCastStart;
        public event Action<SkillRuntime> OnSkillCastComplete;
        public event Action<Unit> OnAttack;
        public event Action<StatusEffectRuntime> OnStatusDataApplied;
        public event Action<StatusEffectRuntime, bool> OnStatusDataRemoved;
        public event Action<float> OnShieldAbsorb;
        public event Action OnMoveStart;
        public event Action OnMoveComplete;

        [Header("컴포넌트")]
        [SerializeField] private Animator m_Animator;
        [SerializeField] private Rigidbody m_Rigidbody;
        [SerializeField] private Collider m_Collider;
        [SerializeField] private AudioSource m_AudioSource;

        [Header("Billboard와 Anchor")]
        [SerializeField] private Transform m_VisualRoot;
        [SerializeField] private Transform m_GroundAnchor;
        [SerializeField] private Transform m_CastAnchor;
        [SerializeField] private Transform m_HitAnchor;
        [SerializeField] private Sprite[] m_RedTeamSprites = Array.Empty<Sprite>();

        [Header("발밑 그림자")]
        [Tooltip("유닛 시각 반경의 지름에 곱하는 지면 그림자의 가로/세로 배율")]
        [SerializeField] private Vector2 m_GroundShadowSize = new Vector2(1f, 0.55f);
        [Tooltip("에어본 시 유지할 최소 그림자 크기 (지상 크기 대비 비율)")]
        [SerializeField, Range(0.01f, 1f)] private float m_GroundShadowMinimumScale = 0.45f;
        [Tooltip("이 높이부터는 그림자가 더 이상 작아지지 않습니다.")]
        [SerializeField, Min(0.01f)] private float m_GroundShadowShrinkHeight = 1.2f;

        [Header("시각 효과")]
        [SerializeField] private Material m_HitFlashMaterial;
        [SerializeField] private Material m_OriginalMaterial;
        [SerializeField, HideInInspector] private GameObject m_HpBarPrefab;

        [Header("사운드")]
        [SerializeField] private AudioClip m_HitSound;
        [SerializeField] private AudioClip m_DeathSound;
        [SerializeField] private AudioClip m_AttackSound;

        private UnitData m_UnitData;
        private UnitStat m_BaseStat;
        private UnitStat m_CurrentStat;
        private UnitStat m_RankBaseStat;
        private readonly UnitStatRankState m_StatRanks = new UnitStatRankState();
        private UnitStat m_StatModifierBuffSum;
        private UnitStat m_StatModifierDebuffSum;
        private UnitStat m_WeaponStatOverride;
        private bool m_HasWeaponStatOverride;
        private BasicAttackData m_BasicAttackOverride;
        private float m_CurrentHp;
        private float m_BasicAttackPowerModifier;
        private float m_AttackCooldown;
        private BasicAttackData m_PendingProjectileAttackData;
        private UnitHandle m_PendingProjectileAttackTarget;
        private float m_PendingProjectileAttackRemaining;
        private bool m_IsSilenced;
        private bool m_IsRooted;
        private float m_BasicAttackMissChance;
        private float m_AirborneVisualHeight;
        private float m_PreviousAirborneVisualHeight;
        private Vector3 m_VisualRootRestPosition;
        private bool m_HasVisualRootRestPosition;
        private bool m_IsInitialized;
        private bool m_IsRegistered;
        private bool m_HoldDeathPresentation;
        private int m_Team;
        private int m_InstanceId;
        private int m_SpawnVersion;
        private int m_CombatLogNumber;

        private Vector3 m_MoveTargetPosition;
        private float m_MoveStopDistance;
        private Vector3 m_FacingDirection;
        private Vector3 m_PreviousSimulationPosition;
        private Vector3 m_SimulationPosition;
        private readonly UnitActionController m_ActionController = new UnitActionController();
        private UnitAnimationPresenter m_AnimationPresenter;
        private UnitGroundShadowPresenter m_GroundShadow;

        private readonly List<StatusEffectRuntime> m_ActiveDataEffects = new List<StatusEffectRuntime>(8);

        private bool m_IsClearingStatusEffects;

        private RuntimeAnimatorController m_CachedAttackController;
        private AnimationClip m_CachedAttackClip;
        private AnimationClip m_CachedDaggerClip;

        private Vector3 m_ForcedMoveTarget;
        private float m_ForcedMoveRemaining;

        // 풀에서 같은 객체가 재사용되어도 이전 순회의 효과로 처리하지 않습니다.
        private readonly struct StatusEffectSnapshot
        {
            public readonly StatusEffectRuntime Effect;
            private readonly int m_Generation;

            public bool IsCurrent => Effect.Generation == m_Generation && Effect.IsActive;

            /// <summary>현재 대여 세대를 기록합니다.</summary>
            public StatusEffectSnapshot(StatusEffectRuntime effect)
            {
                Effect = effect;
                m_Generation = effect.Generation;
            }
        }
        private readonly List<SkillRuntime> m_RuntimeSkills = new List<SkillRuntime>(8);
        private readonly SkillTargetSet m_CastingTargets = new SkillTargetSet();
        private SkillRuntime m_RuntimeSkill;
        private SkillRuntime m_CastingSkill;
        private float m_CastRemaining;
        private UnitDecisionAgent m_RuntimeAI;

        private SpriteRenderer m_SourceSpriteRenderer;
        private SpriteRenderer m_BillboardSpriteRenderer;
        private Renderer[] m_Renderers = Array.Empty<Renderer>();
        private MaterialPropertyBlock m_MaterialPropertyBlock;
        private float m_HitFlashRemaining;
        private GameObject m_PoolSource;

        public UnitData UnitData => m_UnitData;
        public UnitStat BaseStat => m_BaseStat;
        public UnitStat CurrentStat => m_CurrentStat;
        public BasicAttackData CurrentBasicAttackData =>
            m_BasicAttackOverride != null ? m_BasicAttackOverride : m_UnitData?.BasicAttackData;
        public float CurrentHp => m_CurrentHp;
        public float MaxHp => m_CurrentStat.maxHp;
        public float CurrentAttackPower => m_CurrentStat.attackPower;
        public float BasicAttackPower => Mathf.Max(0f, m_RankBaseStat.attackPower *
            UnitStatRankState.Multiplier(m_StatRanks.BasicAttackStage) + m_BasicAttackPowerModifier);
        public float CurrentDefense => m_CurrentStat.defense;
        public float CurrentAttackSpeed => m_CurrentStat.attackSpeed;
        public float CurrentMoveSpeed => m_CurrentStat.moveSpeed;
        public float CurrentAttackRange => m_CurrentStat.attackRange;
        public float AttackInterval => m_CurrentStat.AttackInterval;
        public int Team => m_Team;
        public int InstanceId => m_InstanceId;
        public int SpawnVersion => m_SpawnVersion;
        public bool IsDead => m_IsInitialized && m_CurrentHp <= 0f;
        public UnitActionState ActionState => m_ActionController.State;
        public bool IsStunned => m_ActionController.IsStunned;
        public bool IsAirborne => m_ActionController.IsAirborne;
        public bool IsRooted => m_IsRooted;
        public bool IsBlinded => m_BasicAttackMissChance > 0f;
        public float BasicAttackMissChance => m_BasicAttackMissChance;
        public float AirborneVisualHeight => m_AirborneVisualHeight;
        public bool IsSilenced => m_IsSilenced;
        public bool IsCastingSkill => m_ActionController.IsCasting;
        public bool IsAttacking => m_ActionController.IsAttacking;
        public bool IsMoving => m_ActionController.IsMoving;
        /// <summary>현재 유닛이 바라보는 월드 방향 벡터 (y=0).</summary>
        public Vector3 FacingDirection => m_FacingDirection;
        public Vector3 SimulationPosition => m_SimulationPosition;
        public UnitRuntime Runtime => new UnitRuntime(
            m_InstanceId,
            m_SpawnVersion,
            m_Team,
            m_CurrentHp,
            m_CurrentStat,
            m_SimulationPosition,
            (m_SimulationPosition - m_PreviousSimulationPosition) * 20f,
            new UnitHandle(m_RuntimeAI?.CurrentTarget),
            m_ActionController.State,
            m_AttackCooldown);
        internal bool IsDeathPresentationHeld => m_HoldDeathPresentation;
        public bool CanAttack => m_IsInitialized && m_UnitData.BasicAttackEnabled && !IsDead &&
                                 !BattleSimulation.IsBattleFrozen && m_ForcedMoveRemaining <= 0f &&
                                 m_ActionController.CanStartAction && m_AttackCooldown <= 0f;
        public SkillRuntime Skill => m_RuntimeSkill;
        public IReadOnlyList<SkillRuntime> Skills => m_RuntimeSkills;
        public UnitDecisionAgent AI => m_RuntimeAI;
        public UI_UnitHPBar HpBar { get; set; }
        public IReadOnlyList<StatusEffectRuntime> ActiveDataEffects => m_ActiveDataEffects;
        public Animator Animator => m_Animator;
        public Rigidbody Rigidbody => m_Rigidbody;
        public Collider Collider => m_Collider;
        public Transform VisualRoot => m_VisualRoot;
        public Vector3 GroundPosition => Application.isPlaying && m_IsInitialized
            ? m_SimulationPosition
            : m_GroundAnchor != null ? m_GroundAnchor.position : transform.position;
        public Vector3 CastPosition => m_CastAnchor != null ? m_CastAnchor.position : transform.position + Vector3.up * DefaultCastHeight;
        public Vector3 HitPosition => m_HitAnchor != null ? m_HitAnchor.position : transform.position + Vector3.up * DefaultHitHeight;
        internal GameObject PoolSource => m_PoolSource;

        private void Awake()
        {
            CacheComponents();
            m_AnimationPresenter = new UnitAnimationPresenter(m_Animator);
            m_ActionController.Reset();
            m_AnimationPresenter.Reset();
            EnsureRuntimeVisualHierarchy();
            m_InstanceId = GetHashCode();
            m_MaterialPropertyBlock = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (m_IsInitialized) RegisterRuntime();
        }

        private void OnDisable()
        {
            UnregisterRuntime();
        }

        /// <summary>레지스트리와 스킬 구독, 상태효과 및 체력 표시를 정리합니다.</summary>
        private void OnDestroy()
        {
            UnregisterRuntime();
            ResetRuntimeSkills();
            ClearDataStatusEffects();
            if (HpBar != null)
            {
                HpBar.HideHpBar();
                HpBar = null;
            }
        }

        public void Initialize(UnitData data, int team)
        {
            if (data == null)
            {
                Debug.LogError("[Unit] UnitData 없이 초기화할 수 없습니다.", this);
                return;
            }

            UnregisterRuntime();
            ClearDataStatusEffects();
            ResetRuntimeSkills();

            m_UnitData = data;
            m_SpawnVersion++;
            if (m_SpawnVersion == 0) m_SpawnVersion = 1;
            m_Team = team;
            m_BaseStat = data.BaseStat;
            m_CurrentStat = m_BaseStat;
            m_RankBaseStat = m_BaseStat;
            m_StatRanks.Clear();
            m_CurrentHp = m_BaseStat.maxHp;
            m_BasicAttackPowerModifier = 0f;
            m_StatModifierBuffSum = default;
            m_StatModifierDebuffSum = default;
            m_WeaponStatOverride = default;
            m_HasWeaponStatOverride = false;
            m_BasicAttackOverride = null;
            m_AttackCooldown = 0f;
            ClearPendingProjectileAttack();
            m_IsSilenced = false;
            m_ActionController.Reset();
            m_AnimationPresenter ??= new UnitAnimationPresenter(m_Animator);
            m_AnimationPresenter.Reset();
            Vector3 initialPosition = ClampToBattlefield(transform.position);
            transform.position = initialPosition;
            m_PreviousSimulationPosition = initialPosition;
            m_SimulationPosition = initialPosition;
            m_FacingDirection = transform.forward;
            m_HoldDeathPresentation = false;
            m_CastingSkill = null;
            m_CastingTargets.Clear();

            IReadOnlyList<SkillData> skillDatas = data.SkillDatas;
            if (skillDatas != null)
            {
                for (int i = 0; i < skillDatas.Count; i++)
                {
                    AddRuntimeSkill(skillDatas[i]);
                }
            }
            if (m_RuntimeSkills.Count == 0) AddRuntimeSkill(data.SkillData);
            m_RuntimeSkill = m_RuntimeSkills.Count > 0 ? m_RuntimeSkills[0] : null;

            m_RuntimeAI = data.CreateRuntimeAI(this);
            SetupComponents();
            EnsureRuntimeVisualHierarchy();
            m_IsInitialized = true;

            IReadOnlyList<StatusEffectData> startingEffects = data.StartingStatusEffects;
            if (startingEffects != null)
            {
                for (int i = 0; i < startingEffects.Count; i++)
                    ApplyStatusEffect(startingEffects[i], this);
            }

            OnHpChanged?.Invoke(m_CurrentHp, MaxHp);
            if (gameObject.activeInHierarchy) RegisterRuntime();
        }

        /// <summary>Pool 및 외부 Factory가 사용하는 명시적 Spawn 진입점입니다.</summary>
        public void Spawn(UnitData data, int team, Vector3 position)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            Initialize(data, team);
            gameObject.SetActive(true);
        }

        /// <summary>유닛을 풀로 반환합니다.</summary>
        public void Despawn()
        {
            PoolManager.Require().Units.Return(this);
        }

        public void SetAIActive(bool active)
        {
            if (active) m_RuntimeAI?.Resume();
            else
            {
                m_RuntimeAI?.Pause();
                StopMovement();
            }
        }

        internal void SetPoolSource(GameObject source)
        {
            m_PoolSource = source;
        }

        internal void AssignSimulationId(int unitId)
        {
            m_InstanceId = unitId;
        }

        internal void AssignCombatLogNumber(int number)
        {
            m_CombatLogNumber = Mathf.Max(1, number);
        }

        internal void PrepareForPool()
        {
            SetAIActive(false);
            ClearDataStatusEffects();
            ResetRuntimeSkills();
            StopMovement();
            m_StatRanks.Clear();
            m_ActionController.Reset();
            m_AnimationPresenter?.Reset();
            m_IsInitialized = false;
            m_CurrentHp = 0f;
            m_HoldDeathPresentation = false;
            m_RuntimeAI = null;
            m_RuntimeSkill = null;
            m_CastingSkill = null;
            m_WeaponStatOverride = default;
            m_HasWeaponStatOverride = false;
            m_BasicAttackOverride = null;
            ClearPendingProjectileAttack();
            m_CombatLogNumber = 0;
            m_CastingTargets.Clear();
            m_HitFlashRemaining = 0f;
            ResetMaterialFlash();

            if (HpBar != null)
            {
                HpBar.HideHpBar();
                HpBar = null;
            }

            OnHpChanged = null;
            OnDamaged = null;
            OnHealed = null;
            OnDied = null;
            OnSkillCastStart = null;
            OnSkillCastComplete = null;
            OnAttack = null;
            OnStatusDataApplied = null;
            OnStatusDataRemoved = null;
            OnShieldAbsorb = null;
            OnMoveStart = null;
            OnMoveComplete = null;
        }

        public void OnPoolRent(in PoolSpawnContext context) { }
        public void OnPoolReturn() => PrepareForPool();

        internal void SimulationTick(float deltaTime)
        {
            if (!m_IsInitialized || IsDead) return;

            m_PreviousAirborneVisualHeight = m_AirborneVisualHeight;

            if (m_AttackCooldown > 0f) m_AttackCooldown = Mathf.Max(0f, m_AttackCooldown - deltaTime);
            m_ActionController.Tick(deltaTime);
            UpdatePendingProjectileAttack(deltaTime);

            for (int i = 0; i < m_RuntimeSkills.Count; i++)
                m_RuntimeSkills[i]?.Tick(deltaTime);

            UpdateCasting(deltaTime);
            UpdateDataStatusEffects(deltaTime);
            RefreshControlStates();
            if (IsDead)
            {
                return;
            }
            if (m_ForcedMoveRemaining > 0f)
            {
                m_PreviousSimulationPosition = m_SimulationPosition;
                float fraction = Mathf.Min(1f, deltaTime / m_ForcedMoveRemaining);
                m_SimulationPosition = Vector3.Lerp(m_SimulationPosition, m_ForcedMoveTarget, fraction);
                m_ForcedMoveRemaining = Mathf.Max(0f, m_ForcedMoveRemaining - deltaTime);
                return;
            }
            m_RuntimeAI?.UpdateAI(deltaTime);
            m_PreviousSimulationPosition = m_SimulationPosition;
            UpdateMovement(deltaTime);
        }

        internal void SimulationFrame(float deltaTime, float interpolationAlpha)
        {
            if (!m_IsInitialized || IsDead) return;
            Vector3 previousPosition = transform.position;
            transform.position = Vector3.Lerp(
                m_PreviousSimulationPosition,
                m_SimulationPosition,
                Mathf.Clamp01(interpolationAlpha));
            float actualSpeed = deltaTime > 0f
                ? Vector3.Distance(previousPosition, transform.position) / deltaTime
                : 0f;
            m_AnimationPresenter?.SetActualSpeed(actualSpeed);
            PresentAirborneHeight(Mathf.Lerp(m_PreviousAirborneVisualHeight, m_AirborneVisualHeight,
                Mathf.Clamp01(interpolationAlpha)));
            UpdateFacingDirection();

            if (m_HitFlashRemaining > 0f)
            {
                m_HitFlashRemaining -= deltaTime;
                if (m_HitFlashRemaining <= 0f) ResetMaterialFlash();
            }
        }

        internal void ApplyBillboard(Quaternion cameraRotation)
        {
            m_GroundShadow?.AlignToCamera(cameraRotation);
            if (m_VisualRoot == null) return;
            m_VisualRoot.rotation = cameraRotation;

            if (m_SourceSpriteRenderer != null && m_BillboardSpriteRenderer != null &&
                m_SourceSpriteRenderer != m_BillboardSpriteRenderer)
            {
                m_BillboardSpriteRenderer.sprite = ResolveTeamSprite(m_SourceSpriteRenderer.sprite);
                m_BillboardSpriteRenderer.color = m_SourceSpriteRenderer.color;
                m_BillboardSpriteRenderer.flipY = m_SourceSpriteRenderer.flipY;
                m_BillboardSpriteRenderer.enabled = m_SourceSpriteRenderer.gameObject.activeInHierarchy;

                // 카메라 기준으로 facing 방향의 좌/우를 판단하여 flipX 적용
                Vector3 cameraRight = cameraRotation * Vector3.right;
                bool facingLeft = Vector3.Dot(m_FacingDirection, cameraRight) < 0f;
                // 소스 스프라이트의 원본 flipX를 기본값으로 사용하고, facingLeft이면 반전
                m_BillboardSpriteRenderer.flipX = m_SourceSpriteRenderer.flipX ^ facingLeft;
            }
            else if (m_BillboardSpriteRenderer != null)
            {
                // 소스가 없고 빌보드만 있는 경우에도 플립 적용
                Vector3 cameraRight = cameraRotation * Vector3.right;
                bool facingLeft = Vector3.Dot(m_FacingDirection, cameraRight) < 0f;
                m_BillboardSpriteRenderer.flipX = facingLeft;
            }
        }

        private Sprite ResolveTeamSprite(Sprite source)
        {
            if (m_Team != 0 || source == null || m_RedTeamSprites == null) return source;

            string spriteName = source.name;
            int separator = spriteName.LastIndexOf('_');
            if (separator < 0 || separator == spriteName.Length - 1) return source;

            int frameIndex = 0;
            for (int i = separator + 1; i < spriteName.Length; i++)
            {
                int digit = spriteName[i] - '0';
                if ((uint)digit > 9u) return source;
                frameIndex = frameIndex * 10 + digit;
            }

            if ((uint)frameIndex >= (uint)m_RedTeamSprites.Length) return source;
            return m_RedTeamSprites[frameIndex] != null ? m_RedTeamSprites[frameIndex] : source;
        }

        /// <summary>기본 피해 정보를 구성하여 공통 피해 처리로 전달합니다.</summary>
        public float ApplyDamage(float damage, Unit attacker = null, bool isCritical = false, bool isSkillDamage = false)
        {
            var context = new DamageContext
            {
                Source = new UnitHandle(attacker),
                Target = this,
                Amount = damage,
                IsCritical = isCritical,
                IsSkill = isSkillDamage,
                IsReaction = false
            };
            return ApplyDamage(in context);
        }

        /// <summary>방어·치명타 이후 보호막을 적용하고 실제 잃은 체력을 반환합니다.</summary>
        public float ApplyDamage(in DamageContext sourceContext)
        {
            return ApplyDamageDetailed(in sourceContext).HpLost;
        }

        /// <summary>피해 요청의 실제 HP 감소·보호막 흡수·처치 여부를 함께 반환합니다.</summary>
        public DamageResult ApplyDamageDetailed(in DamageContext sourceContext)
        {
            DamageContext context = sourceContext;
            context.ShieldAbsorbed = 0f;
            if (IsDead || BattleSimulation.IsBattleFrozen || context.Target != this || context.Amount <= 0f)
            {
                return default;
            }

            float previousRatio = m_CurrentHp / Mathf.Max(1f, MaxHp);
            if (!context.IgnoreDefense)
            {
                context.Amount = Mathf.Max(1f, context.Amount - m_CurrentStat.defense);
            }
            if (context.IsCritical)
            {
                context.Amount *= 1.5f;
            }

            for (int i = 0; i < m_RuntimeSkills.Count && context.Amount > 0f; i++)
                m_RuntimeSkills[i]?.ModifyIncomingDamage(ref context);

            using (UnityEngine.Pool.ListPool<StatusEffectSnapshot>.Get(out var effects))
            {
                CaptureStatusEffects(effects);
                for (int i = 0; i < effects.Count && context.Amount > 0f; i++)
                {
                    if (effects[i].IsCurrent)
                    {
                        effects[i].Effect.ModifyIncomingDamage(ref context);
                    }
                }
            }

            float finalDamage = 0f;
            if (IsDead)
            {
                return new DamageResult(0f, context.ShieldAbsorbed, false);
            }
            if (!IsDead && context.Amount > 0f)
            {
                finalDamage = Mathf.Min(m_CurrentHp, context.Amount);
                m_CurrentHp = Mathf.Max(0f, m_CurrentHp - finalDamage);
            }

            Unit attacker = context.Source.Unit;
            OnDamaged?.Invoke(finalDamage, attacker, context.IsCritical);
            EnqueueSkillEvent(
                SkillTriggerType.OnDamaged,
                this,
                attacker,
                this,
                finalDamage,
                context.IsSkill,
                context.IsCritical,
                context.IsReaction);
            OnHpChanged?.Invoke(m_CurrentHp, MaxHp);
            PlayHitEffect();
            if (Application.isPlaying)
            {
                UnitHpBarPresenter.NotifyDamaged(this);
            }

            float currentRatio = m_CurrentHp / Mathf.Max(1f, MaxHp);
            if (previousRatio > 0.25f && currentRatio <= 0.25f && m_CurrentHp > 0f)
            {
                EnqueueSkillEvent(
                    SkillTriggerType.OnLowHealth,
                    this,
                    attacker,
                    this,
                    finalDamage,
                    context.IsSkill,
                    context.IsCritical,
                    context.IsReaction);
            }

            if (m_CurrentHp <= 0f)
            {
                if (TryReviveAfterLethalDamage())
                    return new DamageResult(finalDamage, context.ShieldAbsorbed, false);
                Die(attacker);
                if (attacker != null)
                {
                    EnqueueSkillEvent(
                        SkillTriggerType.OnKill,
                        attacker,
                        attacker,
                        this,
                        finalDamage,
                        context.IsSkill,
                        context.IsCritical,
                        context.IsReaction);
                }
            }
            return new DamageResult(finalDamage, context.ShieldAbsorbed, finalDamage > 0f && IsDead);
        }

        /// <summary>기본 회복 정보를 구성하여 공통 회복 처리로 전달합니다.</summary>
        public float Heal(float amount, Unit caster = null)
        {
            var context = new HealContext
            {
                Source = new UnitHandle(caster),
                Target = this,
                Amount = amount,
                IsSkill = false,
                IsReaction = false
            };
            return Heal(in context);
        }

        /// <summary>진행 중인 전투에서 체력을 회복하고 실제 회복량을 알립니다.</summary>
        public float Heal(in HealContext context)
        {
            if (IsDead || BattleSimulation.IsBattleFrozen || context.Target != this || context.Amount <= 0f)
            {
                return 0f;
            }
            float previous = m_CurrentHp;
            m_CurrentHp = Mathf.Min(MaxHp, m_CurrentHp + context.Amount);
            float actual = m_CurrentHp - previous;
            if (actual <= 0f) return 0f;

            OnHealed?.Invoke(actual, context.Source.Unit);
            OnHpChanged?.Invoke(m_CurrentHp, MaxHp);
            if (Application.isPlaying) UnitHpBarPresenter.NotifyDamaged(this);
            return actual;
        }

        private void Die(Unit killer)
        {
            if (!m_IsInitialized) return;
            ClearDataStatusEffects();
            m_RuntimeAI?.Deactivate();
            StopMovement();
            ClearPendingProjectileAttack();
            m_ActionController.MarkDead();
            if (m_Collider != null) m_Collider.enabled = false;
            UnitRegistry.NotifyDeath(this);
            OnDied?.Invoke(killer);
            PlayConfiguredOrCatalogSfx(m_DeathSound, SfxIds.UnitDeath);
            m_AnimationPresenter?.PlayDeath();
            if (!m_HoldDeathPresentation) gameObject.SetActive(false);
        }

        private bool TryReviveAfterLethalDamage()
        {
            for (int i = 0; i < m_RuntimeSkills.Count; i++)
            {
                if (!m_RuntimeSkills[i].TryPreventDeath(out float ratio)) continue;
                CancelCast();
                StopMovement();
                ClearPendingProjectileAttack();
                m_ForcedMoveRemaining = 0f;
                ClearDataStatusEffects();
                m_CurrentHp = Mathf.Max(1f, MaxHp * Mathf.Clamp01(ratio));
                LogCombatAction(SkillCombatLogUtility.GetSkillLogName(m_RuntimeSkills[i]),
                    this, m_CurrentHp, "부활 회복 HP");
                m_ActionController.Reset();
                m_ActionController.TryBeginAttack(.4f);
                m_AnimationPresenter?.PlayRevive();
                OnHpChanged?.Invoke(m_CurrentHp, MaxHp);
                return true;
            }
            return false;
        }

        /// <summary>기본 공격 전용 증감은 스킬의 공격력 계수와 분리합니다.</summary>
        public void AdjustBasicAttackPower(float delta) => m_BasicAttackPowerModifier += delta;

        public int GetStatRank(UnitRankStat stat) => m_StatRanks.GetStage(stat);
        public int GetBasicAttackRank() => m_StatRanks.BasicAttackStage;

        public int ChangeStatRank(UnitRankStat stat, int delta)
        {
            int changed = m_StatRanks.ChangePermanent(stat, delta);
            RecalculateStats();
            return changed;
        }

        public void AdjustTemporaryStatRank(UnitRankStat stat, int delta)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            int previousStage = GetStatRank(stat);
#endif
            m_StatRanks.AdjustTemporary(stat, delta);
            RecalculateStats();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            LogStatRankChange(stat, previousStage, GetStatRank(stat));
#endif
        }

        public void RemoveStatusEffects(StatusEffectData data)
        {
            if (data == null) return;
            using (UnityEngine.Pool.ListPool<StatusEffectSnapshot>.Get(out var effects))
            {
                CaptureStatusEffects(effects);
                for (int i = 0; i < effects.Count; i++)
                    if (effects[i].IsCurrent && effects[i].Effect.Data == data) RemoveStatusEffect(effects[i].Effect);
            }
        }

        internal void HoldDeathPresentation()
        {
            if (IsDead) m_HoldDeathPresentation = true;
        }

        internal void CompleteDeathPresentation()
        {
            m_HoldDeathPresentation = false;
            if (IsDead && gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void Attack(Unit target) => TryAttack(target);

        public bool TryAttack(Unit target)
        {
            if (!CanAttack || target == null || target.IsDead || target.Team == Team) return false;

            BasicAttackData attackData = CurrentBasicAttackData;
            if (attackData == null) return false;

            float attackAnimationLock = ResolveAttackAnimationLock(attackData);
            if (!m_ActionController.TryBeginAttack(attackAnimationLock)) return false;

            m_AttackCooldown = AttackInterval;
            m_AnimationPresenter?.PlayAttack(attackData);
            PlayClip(m_AttackSound);

            if (attackData?.Delivery?.UsesReleaseTiming == true)
            {
                float releaseDelay = ResolveProjectileAttackReleaseDelay(attackData, attackAnimationLock);
                SchedulePendingProjectileAttack(attackData, target, releaseDelay);
                return true;
            }

            if (!attackData.TryExecute(this, target))
            {
                m_ActionController.Tick(attackAnimationLock);
                m_AttackCooldown = attackData.FailureRetryDelay;
                return false;
            }

            OnAttack?.Invoke(target);
            return true;
        }

        /// <summary>Called once at melee execution or projectile release; flight preserves the result.</summary>
        public bool RollBasicAttackMiss()
            => m_BasicAttackMissChance >= 1f ||
               m_BasicAttackMissChance > 0f && UnityEngine.Random.value < m_BasicAttackMissChance;

        private void SchedulePendingProjectileAttack(BasicAttackData attackData, Unit target, float releaseDelay)
        {
            m_PendingProjectileAttackData = attackData;
            m_PendingProjectileAttackTarget = new UnitHandle(target);
            m_PendingProjectileAttackRemaining = Mathf.Max(0f, releaseDelay);
        }

        private void UpdatePendingProjectileAttack(float deltaTime)
        {
            if (m_PendingProjectileAttackData == null) return;
            if (IsStunned || IsAirborne)
            {
                ClearPendingProjectileAttack();
                return;
            }

            m_PendingProjectileAttackRemaining =
                Mathf.Max(0f, m_PendingProjectileAttackRemaining - deltaTime);
            if (m_PendingProjectileAttackRemaining > 0f) return;

            BasicAttackData attackData = m_PendingProjectileAttackData;
            Unit target = m_PendingProjectileAttackTarget.Unit;
            ClearPendingProjectileAttack();

            if (target == null || target.IsDead || target.Team == Team) return;
            if (attackData.TryExecute(this, target))
            {
                OnAttack?.Invoke(target);
                return;
            }

            m_AttackCooldown = Mathf.Min(m_AttackCooldown, attackData.FailureRetryDelay);
        }

        private void ClearPendingProjectileAttack()
        {
            m_PendingProjectileAttackData = null;
            m_PendingProjectileAttackTarget = default;
            m_PendingProjectileAttackRemaining = 0f;
        }

        private float ResolveAttackAnimationLock(BasicAttackData attackData = null)
        {
            AnimationClip clip = FindPreferredAttackClip(attackData);
            float bestLength = clip != null ? clip.length : 0f;

            if (bestLength <= 0f && attackData?.Delivery is ImmediateAttackDelivery)
                return ResolveAttackAnimationLock();

            return Mathf.Max(MinimumAttackAnimationLock, bestLength);
        }

        private float ResolveProjectileAttackReleaseDelay(BasicAttackData attackData, float fallbackLock)
        {
            AnimationClip clip = FindPreferredAttackClip(attackData);
            float clipLength = clip != null ? clip.length : fallbackLock;
            float frameRate = clip != null && clip.frameRate > 0f
                ? clip.frameRate
                : DefaultAnimationFrameRate;
            float frameOffset = attackData != null
                ? attackData.ProjectileReleaseFrameOffset
                : ProjectileReleaseFrameOffset;
            float releaseDelay = clipLength - (frameOffset / frameRate);
            return Mathf.Clamp(releaseDelay, 0f, fallbackLock);
        }

        /// <summary>컨트롤러가 바뀔 때만 공격 클립 목록을 읽고 이후에는 캐시를 사용합니다.</summary>
        private AnimationClip FindPreferredAttackClip(BasicAttackData attackData)
        {
            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
            {
                return null;
            }

            RuntimeAnimatorController controller = m_Animator.runtimeAnimatorController;
            if (m_CachedAttackController != controller)
            {
                m_CachedAttackController = controller;
                m_CachedAttackClip = FindLongestClip(controller, "Attack");
                m_CachedDaggerClip = FindLongestClip(controller, "DaggerAttack");
            }

            if (attackData?.Delivery is ImmediateAttackDelivery && m_CachedDaggerClip != null)
            {
                return m_CachedDaggerClip;
            }
            return m_CachedAttackClip;
        }

        private static AnimationClip FindLongestClip(RuntimeAnimatorController controller, string clipName)
        {
            AnimationClip[] clips = controller.animationClips;
            AnimationClip bestClip = null;
            float bestLength = 0f;
            for (int i = 0; clips != null && i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;
                if (!clip.name.Equals(clipName, StringComparison.OrdinalIgnoreCase)) continue;
                if (bestClip != null && clip.length <= bestLength) continue;

                bestClip = clip;
                bestLength = clip.length;
            }

            return bestClip;
        }

        internal void NotifyBasicAttackHit(
            Unit target,
            float actualDamage,
            bool critical,
            bool isReaction)
        {
            if (target == null || actualDamage <= 0f) return;
            LogCombatAction("기본 공격", target, actualDamage, "피해");
            EnqueueSkillEvent(
                SkillTriggerType.OnAttack,
                this,
                this,
                target,
                actualDamage,
                false,
                critical,
                isReaction);
        }

        /// <summary>개발 빌드에서만 인수 평가와 상세 전투 로그를 수행합니다.</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal void LogCombatAction(string actionName, Unit target, float amount, string resultType)
        {
            string sourceLabel = BuildCombatLogLabel();
            string targetLabel = target != null ? target.BuildCombatLogLabel() : "대상 없음";
            Debug.Log(
                $"{sourceLabel}이(가) {targetLabel}에게 {actionName}을 사용하여 {amount:0.##}의 {resultType}을(를) 줌.",
                this);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal void LogDefenseReduction(
            string actionName,
            Unit target,
            float amount,
            float previousDefense,
            float currentDefense)
        {
            if (amount <= 0f) return;

            string sourceLabel = BuildCombatLogLabel();
            string targetLabel = target != null ? target.BuildCombatLogLabel() : "대상 없음";
            Debug.Log(
                $"{sourceLabel}이(가) {targetLabel}에게 {actionName}을 사용하여 방어력을 {amount:0.##} 감소시킴. ({previousDefense:0.##} -> {currentDefense:0.##})",
                this);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal void LogHunterModeChange(string modeName)
        {
            string teamName = m_Team == 0 ? "Red" : "Blue";
            int logNumber = m_CombatLogNumber > 0 ? m_CombatLogNumber : 1;
            Debug.Log(
                $"팀 {teamName} 유닛 사냥꾼 (n : {logNumber}) 이(가) 현재 {modeName} 모드입니다.",
                this);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        internal void LogCombatEvent(string actionName, Unit target, string details)
        {
            string targetLabel = target != null ? target.BuildCombatLogLabel() : "대상 없음";
            Debug.Log($"{BuildCombatLogLabel()} → {targetLabel} [{actionName}] {details}", this);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void LogStatusEvent(StatusEffectRuntime effect, string operation, Unit caster = null)
        {
            Unit source = caster != null ? caster : effect.Caster.Unit;
            if (source == null) source = this;
            string duration = effect.IsPermanent ? "영구" : $"잔여 {Mathf.Max(0f, effect.RemainingTime):0.##}초";
            source.LogCombatEvent(effect.Data.EffectName, this,
                $"상태효과 {operation} ({duration}, 중첩 {effect.Stacks})");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void LogStatRankChange(UnitRankStat stat, int previous, int current)
        {
            if (previous == current) return;
            string statName = stat switch
            {
                UnitRankStat.MaxHp => "최대 체력",
                UnitRankStat.AttackPower => "공격력",
                UnitRankStat.Defense => "방어력",
                UnitRankStat.AttackSpeed => "공격속도",
                UnitRankStat.MoveSpeed => "이동속도",
                UnitRankStat.AttackRange => "사거리",
                UnitRankStat.BasicAttackPower => "기본 공격력",
                _ => stat.ToString()
            };
            LogCombatEvent("스탯 변화", this, $"{statName} {previous:+0;-0;0}단계 → {current:+0;-0;0}단계");
        }

        private string BuildCombatLogLabel()
        {
            string teamName = m_Team == 0 ? "Red" : "Blue";
            string unitName = !string.IsNullOrWhiteSpace(m_UnitData?.UnitName)
                ? m_UnitData.UnitName
                : name;
            int logNumber = m_CombatLogNumber > 0 ? m_CombatLogNumber : 1;
            return $"팀 {teamName} 유닛 {unitName} (n : {logNumber})";
        }

        public bool TryUseSkill(Unit target = null)
            => TryUseSkill(new SkillUseRequest(target));

        public bool TryUseSkill(Vector3 groundPosition)
            => TryUseSkill(new SkillUseRequest(groundPosition));

        /// <summary>사거리와 개별 조건을 만족하는 액티브 스킬이 있는지 부작용 없이 검사합니다.</summary>
        public bool CanUseSkill(in SkillUseRequest request)
        {
            if (m_IsSilenced || IsDead || m_ForcedMoveRemaining > 0f || !m_ActionController.CanStartAction)
            {
                return false;
            }

            for (int i = 0; i < m_RuntimeSkills.Count; i++)
            {
                SkillRuntime skill = m_RuntimeSkills[i];
                if (skill != null && skill.Data.SkillType == SkillType.Active &&
                    skill.TryResolve(request, m_CastingTargets))
                {
                    m_CastingTargets.Clear();
                    return true;
                }
            }

            m_CastingTargets.Clear();
            return false;
        }

        /// <summary>개별 타기팅과 조건을 만족하는 첫 액티브 스킬의 시전을 시작합니다.</summary>
        public bool TryUseSkill(in SkillUseRequest request)
        {
            if (m_IsSilenced || IsDead || m_ForcedMoveRemaining > 0f || !m_ActionController.CanStartAction)
            {
                return false;
            }

            for (int i = 0; i < m_RuntimeSkills.Count; i++)
            {
                SkillRuntime skill = m_RuntimeSkills[i];
                if (skill == null || skill.Data.SkillType != SkillType.Active || !skill.CanUse)
                {
                    continue;
                }

                if (!skill.TryResolve(request, m_CastingTargets))
                {
                    continue;
                }

                BeginCast(skill);
                return true;
            }
            return false;
        }

        public bool UseSkill(SkillRuntime skill, Unit target = null)
            => UseSkill(skill, new SkillUseRequest(target));

        public bool UseSkill(SkillRuntime skill, Vector3 position)
            => UseSkill(skill, new SkillUseRequest(position));

        /// <summary>이 유닛이 소유한 액티브 스킬만 명시적으로 시전합니다.</summary>
        private bool UseSkill(SkillRuntime skill, in SkillUseRequest request)
        {
            if (skill == null || skill.Owner != this || skill.Data.SkillType != SkillType.Active ||
                !skill.CanUse || m_IsSilenced || IsDead || m_ForcedMoveRemaining > 0f ||
                !m_ActionController.CanStartAction)
            {
                return false;
            }

            if (!skill.TryResolve(request, m_CastingTargets))
            {
                return false;
            }

            BeginCast(skill);
            return true;
        }

        private void BeginCast(SkillRuntime skill)
        {
            if (!m_ActionController.TryBeginCast(skill.Data.CastTime)) return;
            m_CastingSkill = skill;
            m_CastRemaining = skill.Data.CastTime;
            skill.NotifyCastStarted();
            m_AnimationPresenter?.PlayCast();
            OnSkillCastStart?.Invoke(skill);
            if (m_CastRemaining <= 0f) CompleteCast();
        }

        private void UpdateCasting(float deltaTime)
        {
            if (!IsCastingSkill || m_CastingSkill == null) return;
            if (IsStunned || IsAirborne || IsDead)
            {
                CancelCast();
                return;
            }

            m_CastRemaining -= deltaTime;
            if (m_CastRemaining <= 0f) CompleteCast();
        }

        private void CompleteCast()
        {
            SkillRuntime skill = m_CastingSkill;
            m_ActionController.CompleteCast();
            m_CastingSkill = null;
            m_CastRemaining = 0f;

            SkillExecutionResult result = skill != null
                ? skill.Execute(m_CastingTargets)
                : SkillExecutionResult.Interrupted;
            skill?.NotifyCastFinished();
            m_CastingTargets.Clear();
            if (result == SkillExecutionResult.Success)
            {
                SoundManager.Instance?.PlaySfx(SfxIds.UnitSkill, -1f);
                OnSkillCastComplete?.Invoke(skill);
            }
        }

        public void CancelCasting() => CancelCast();

        private void CancelCast()
        {
            m_CastingSkill?.NotifyCastFinished();
            m_ActionController.CompleteCast();
            m_CastingSkill = null;
            m_CastRemaining = 0f;
            m_CastingTargets.Clear();
        }

        public StatusEffectRuntime ApplyStatusEffect(StatusEffectData data, Unit caster = null, float durationOverride = -1f)
        {
            if (data == null || IsDead || m_IsClearingStatusEffects || BattleSimulation.IsBattleFrozen)
            {
                return null;
            }

            for (int i = 0; i < m_ActiveDataEffects.Count; i++)
            {
                StatusEffectRuntime existing = m_ActiveDataEffects[i];
                if (existing.Data != data || !existing.IsActive)
                {
                    continue;
                }
                existing.Refresh(durationOverride);
                RefreshControlStates();
                if (existing.IsActive) LogStatusEvent(existing, "갱신", caster);
                return existing;
            }

            StatusEffectRuntime runtime = StatusEffectRuntimePool.Rent();
            runtime.Initialize(data, this, caster, durationOverride);
            m_ActiveDataEffects.Add(runtime);
            runtime.Apply();
            RefreshControlStates();
            if (runtime.Owner != this || !runtime.IsActive)
            {
                return null;
            }
            OnStatusDataApplied?.Invoke(runtime);
            if (runtime.Owner == this && runtime.IsActive) LogStatusEvent(runtime, "적용");
            return runtime;
        }

        public void RemoveStatusEffect(StatusEffectRuntime effect, bool expired = false)
        {
            if (effect == null) return;
            int index = m_ActiveDataEffects.IndexOf(effect);
            if (index < 0) return;
            m_ActiveDataEffects.RemoveAt(index);
            LogStatusEvent(effect, expired ? "만료" : "제거");
            OnStatusDataRemoved?.Invoke(effect, expired);
            effect.Release(expired);
            StatusEffectRuntimePool.Return(effect);
            RefreshControlStates();
        }

        public StatusEffectRuntime FindActiveEffect(StatusEffectData data)
        {
            if (data == null) return null;
            for (int i = 0; i < m_ActiveDataEffects.Count; i++)
                if (m_ActiveDataEffects[i].Data == data && m_ActiveDataEffects[i].IsActive)
                {
                    return m_ActiveDataEffects[i];
                }
            return null;
        }

        private void RefreshControlStates()
        {
            bool stunned = false;
            bool silenced = false;
            bool rooted = false;
            bool airborne = false;
            float missChance = 0f;
            float visualHeight = 0f;
            for (int i = 0; i < m_ActiveDataEffects.Count; i++)
            {
                StatusEffectRuntime effect = m_ActiveDataEffects[i];
                stunned |= effect.GrantsStun;
                silenced |= effect.GrantsSilence;
                rooted |= effect.GrantsRoot;
                airborne |= effect.GrantsAirborne;
                missChance = Mathf.Max(missChance, effect.BasicAttackMissChance);
                visualHeight = Mathf.Max(visualHeight, effect.AirborneVisualHeight);
            }
            bool becameStunned = !IsStunned && stunned;
            bool becameAirborne = !IsAirborne && airborne;
            bool becameRooted = !m_IsRooted && rooted;
            bool wasProtectedAction = IsAttacking || IsCastingSkill;
            m_IsSilenced = silenced;
            m_IsRooted = rooted;
            m_BasicAttackMissChance = Mathf.Clamp01(missChance);
            m_AirborneVisualHeight = visualHeight;
            if (becameStunned || becameAirborne || becameRooted)
            {
                StopMovement();
            }
            m_ActionController.SetControlStates(stunned, airborne);
            if (stunned || airborne) ClearPendingProjectileAttack();
            if (stunned || airborne || silenced) CancelCast();
            if ((becameStunned || becameAirborne) && wasProtectedAction)
                m_AnimationPresenter?.PlayControlInterrupt();
            if (!airborne)
            {
                m_PreviousAirborneVisualHeight = 0f;
                PresentAirborneHeight(0f);
            }
        }

        private void PresentAirborneHeight(float height)
        {
            m_GroundShadow?.PresentHeight(height);
            if (m_VisualRoot == null) return;
            if (!m_HasVisualRootRestPosition)
            {
                m_VisualRootRestPosition = m_VisualRoot.localPosition;
                m_HasVisualRootRestPosition = true;
            }
            Vector3 position = m_VisualRootRestPosition + Vector3.up * height;
            if (m_VisualRoot.localPosition != position) m_VisualRoot.localPosition = position;
        }

        internal void ClearBattleEndControlEffects()
        {
            using (UnityEngine.Pool.ListPool<StatusEffectSnapshot>.Get(out var effects))
            {
                CaptureStatusEffects(effects);
                foreach (StatusEffectSnapshot entry in effects)
                    if (entry.IsCurrent && entry.Effect.Data.Behavior?.ClearsOnBattleEnd == true)
                        RemoveStatusEffect(entry.Effect);
            }
            m_StatRanks.ClearPermanent();
            RecalculateStats();
            m_ForcedMoveRemaining = 0f;
        }

        internal void OnShieldAbsorbCallback(float amount) => OnShieldAbsorb?.Invoke(amount);

        internal void ApplyStatModifier(UnitStat modifier, bool isBuff)
        {
            if (isBuff) m_StatModifierBuffSum += modifier;
            else m_StatModifierDebuffSum += modifier;
            RecalculateStats();
        }

        internal void RemoveStatModifier(UnitStat modifier, bool isBuff)
        {
            if (isBuff) m_StatModifierBuffSum -= modifier;
            else m_StatModifierDebuffSum -= modifier;
            RecalculateStats();
        }

        public void MoveTo(
            Vector3 targetPosition,
            float stopDistance = 0f)
        {
            if (IsDead || IsStunned || IsAirborne || IsRooted || m_ForcedMoveRemaining > 0f)
            {
                return;
            }

            targetPosition.y = m_SimulationPosition.y;

            // AI가 전장 밖 목적지를 계산하더라도 안쪽으로 보정한다.
            targetPosition = ClampToBattlefield(targetPosition);

            bool wasMoving = IsMoving;

            m_MoveTargetPosition = targetPosition;
            m_MoveStopDistance = Mathf.Max(0f, stopDistance);

            m_ActionController.SetMoveIntent(true);

            if (!wasMoving && IsMoving)
            {
                OnMoveStart?.Invoke();
            }
        }

        public void StopMovement()
        {
            if (!IsMoving) return;
            m_ActionController.SetMoveIntent(false);
            if (m_Rigidbody != null && !m_Rigidbody.isKinematic)
            {
                m_Rigidbody.linearVelocity = Vector3.zero;
            }
            OnMoveComplete?.Invoke();
        }

        private void UpdateMovement(float deltaTime)
        {
            if (!IsMoving || IsStunned || IsAirborne || IsRooted || m_CurrentStat.moveSpeed <= 0f)
            {
                return;
            }

            Vector3 current = m_SimulationPosition;
            Vector3 delta = m_MoveTargetPosition - current;
            delta.y = 0f;

            float stopDistance = m_MoveStopDistance;

            if (delta.sqrMagnitude <= stopDistance * stopDistance)
            {
                StopMovement();
                return;
            }

            Vector3 direction = delta.normalized;

            Vector3 separation = UnitRegistry.CalculateSeparation(
                this,
                (m_UnitData?.VisualRadius ?? 0.5f) * 2f);

            Vector3 combinedDirection =
                direction + separation * 0.35f;

            if (combinedDirection.sqrMagnitude > 0.0001f)
            {
                direction = combinedDirection.normalized;
            }

            float distance = Mathf.Min(
                delta.magnitude - stopDistance,
                m_CurrentStat.moveSpeed * deltaTime);

            Vector3 candidatePosition =
                current + direction * Mathf.Max(0f, distance);

            // separation을 포함한 실제 최종 위치를 제한한다.
            m_SimulationPosition =
                ClampToBattlefield(candidatePosition);

            if (direction.sqrMagnitude > 0.0001f)
            {
                transform.rotation =
                    Quaternion.LookRotation(direction, Vector3.up);

                m_FacingDirection = direction;
            }
        }

        /// <summary>상태효과를 갱신하며 도중 사망이나 콜백으로 제거된 효과를 중복 반환하지 않습니다.</summary>
        private void UpdateDataStatusEffects(float deltaTime)
        {
            using (UnityEngine.Pool.ListPool<StatusEffectSnapshot>.Get(out var effects))
            {
                CaptureStatusEffects(effects);
                for (int i = effects.Count - 1; i >= 0; i--)
                {
                    StatusEffectSnapshot entry = effects[i];
                    if (!entry.IsCurrent)
                    {
                        continue;
                    }

                    bool keep = entry.Effect.Tick(deltaTime);
                    if (!keep && entry.Effect.Owner == this)
                    {
                        RemoveStatusEffect(entry.Effect, true);
                    }
                }
            }

            // 소진된 영구 보호막도 목록에서 정리합니다.
            for (int i = m_ActiveDataEffects.Count - 1; i >= 0; i--)
            {
                if (i < m_ActiveDataEffects.Count && !m_ActiveDataEffects[i].IsActive)
                {
                    RemoveStatusEffect(m_ActiveDataEffects[i], true);
                }
            }
        }

        /// <summary>공격·시전을 중단하고 AI 목적지보다 우선하는 강제 이동을 시작합니다.</summary>
        public bool ApplyForcedMovement(Vector3 destination, float duration = 0.2f)
        {
            if (IsDead || BattleSimulation.IsBattleFrozen)
            {
                return false;
            }

            CancelCast();
            ClearPendingProjectileAttack();
            m_ActionController.Reset();
            RefreshControlStates();
            destination.y = m_SimulationPosition.y;
            m_ForcedMoveTarget = ClampToBattlefield(destination);
            m_ForcedMoveRemaining = Mathf.Max(0.01f, duration);
            return true;
        }

        /// <summary>재진입 콜백과 분리된 목록에 현재 효과의 대여 세대를 기록합니다.</summary>
        private void CaptureStatusEffects(List<StatusEffectSnapshot> output)
        {
            for (int i = 0; i < m_ActiveDataEffects.Count; i++)
            {
                output.Add(new StatusEffectSnapshot(m_ActiveDataEffects[i]));
            }
        }

        /// <summary>목록에서 먼저 분리한 뒤 해제하여 제거 콜백의 재진입을 안전하게 처리합니다.</summary>
        private void ClearDataStatusEffects()
        {
            m_ForcedMoveRemaining = 0f;
            if (m_IsClearingStatusEffects)
            {
                return;
            }

            m_IsClearingStatusEffects = true;
            try
            {
                while (m_ActiveDataEffects.Count > 0)
                {
                    int i = m_ActiveDataEffects.Count - 1;
                    StatusEffectRuntime effect = m_ActiveDataEffects[i];
                    m_ActiveDataEffects.RemoveAt(i);
                    effect.Release(false);
                    StatusEffectRuntimePool.Return(effect);
                }
            }
            finally
            {
                m_IsClearingStatusEffects = false;
                RefreshControlStates();
            }
        }

        /// <summary>현재 무기를 기본값으로 적용한 뒤 버프와 디버프를 합성합니다.</summary>
        private void RecalculateStats()
        {
            float hpRatio = MaxHp > 0f ? m_CurrentHp / MaxHp : 1f;
            UnitStat effectiveBase = m_BaseStat;
            if (m_HasWeaponStatOverride)
            {
                effectiveBase.attackPower = m_WeaponStatOverride.attackPower;
                effectiveBase.attackSpeed = m_WeaponStatOverride.attackSpeed;
                effectiveBase.attackRange = m_WeaponStatOverride.attackRange;
            }

            m_RankBaseStat = effectiveBase + m_StatModifierBuffSum - m_StatModifierDebuffSum;
            m_CurrentStat = m_StatRanks.Apply(m_RankBaseStat);
            m_CurrentStat.maxHp = Mathf.Max(1f, m_CurrentStat.maxHp);
            m_CurrentStat.attackPower = Mathf.Max(0f, m_CurrentStat.attackPower);
            m_CurrentStat.defense = Mathf.Max(0f, m_CurrentStat.defense);
            m_CurrentStat.attackSpeed = Mathf.Max(0.01f, m_CurrentStat.attackSpeed);
            m_CurrentStat.moveSpeed = Mathf.Max(0f, m_CurrentStat.moveSpeed);
            m_CurrentStat.attackRange = Mathf.Max(0f, m_CurrentStat.attackRange);
            m_CurrentHp = Mathf.Clamp(m_CurrentStat.maxHp * hpRatio, 0f, m_CurrentStat.maxHp);
        }

        public void SetWeaponOverride(
            BasicAttackData attackData,
            float attackPower,
            float attackSpeed,
            float attackRange)
        {
            m_BasicAttackOverride = attackData;
            m_WeaponStatOverride = m_CurrentStat;
            m_WeaponStatOverride.attackPower = Mathf.Max(0f, attackPower);
            m_WeaponStatOverride.attackSpeed = Mathf.Max(0.01f, attackSpeed);
            m_WeaponStatOverride.attackRange = Mathf.Max(0f, attackRange);
            m_HasWeaponStatOverride = true;
            RecalculateStats();
        }

        public void ClearWeaponOverride()
        {
            m_BasicAttackOverride = null;
            m_WeaponStatOverride = default;
            m_HasWeaponStatOverride = false;
            RecalculateStats();
        }

        private void AddRuntimeSkill(SkillData skillData)
        {
            if (skillData == null) return;
            m_RuntimeSkills.Add(skillData.CreateRuntime(this));
        }

        private void ResetRuntimeSkills()
        {
            for (int i = 0; i < m_RuntimeSkills.Count; i++)
                m_RuntimeSkills[i]?.Reset();
            m_RuntimeSkills.Clear();
        }

        internal void DispatchSkillTrigger(in SkillTriggerContext context)
        {
            if (!context.Receiver.IsValid || context.Receiver.Unit != this) return;
            for (int i = 0; i < m_RuntimeSkills.Count; i++)
                m_RuntimeSkills[i]?.HandleTrigger(context);
        }

        public void NotifyBattleStarted()
            => EnqueueSkillEvent(
                SkillTriggerType.OnBattleStart,
                this,
                this,
                this,
                0f,
                false,
                false,
                false);

        /// <summary>진행 중인 행동을 중단하고 종료 알림을 즉시 전달합니다.</summary>
        public void NotifyBattleEnded()
        {
            CancelCast();
            ClearPendingProjectileAttack();
            StopMovement();
            m_ForcedMoveRemaining = 0f;
            var context = new SkillTriggerContext
            {
                Trigger = SkillTriggerType.OnBattleEnd,
                Receiver = new UnitHandle(this),
                Source = new UnitHandle(this),
                Target = new UnitHandle(this)
            };
            DispatchSkillTrigger(in context);
        }

        private static void EnqueueSkillEvent(
            SkillTriggerType trigger,
            Unit receiver,
            Unit source,
            Unit target,
            float amount,
            bool isSkill,
            bool isCritical,
            bool isReaction)
        {
            var context = new SkillTriggerContext
            {
                Trigger = trigger,
                Receiver = new UnitHandle(receiver),
                Source = new UnitHandle(source),
                Target = new UnitHandle(target),
                Amount = amount,
                Position = target != null ? target.GroundPosition : default,
                Flags = (isSkill ? SkillEventFlags.Skill : SkillEventFlags.None) |
                        (isCritical ? SkillEventFlags.Critical : SkillEventFlags.None) |
                        (isReaction ? SkillEventFlags.Reaction : SkillEventFlags.None)
            };
            BattleSimulation.EnqueueSkillEvent(in context);
        }

        private void SetupComponents()
        {
            string teamName = m_Team == 0 ? RedTeamTag : BlueTeamTag;
            gameObject.tag = teamName;
            int teamLayer = LayerMask.NameToLayer(teamName);
            if (teamLayer >= 0) SetLayerRecursively(transform, teamLayer);

            if (m_Rigidbody != null)
            {
                m_Rigidbody.isKinematic = true;
                m_Rigidbody.useGravity = false;
                m_Rigidbody.constraints = RigidbodyConstraints.FreezeRotationX |
                                          RigidbodyConstraints.FreezeRotationZ |
                                          RigidbodyConstraints.FreezePositionY;
            }
            if (m_Collider != null)
            {
                m_Collider.enabled = true;
                m_Collider.isTrigger = true;
            }
        }

        private void CacheComponents()
        {
            if (m_Animator == null) m_Animator = GetComponentInChildren<Animator>(true);
            if (m_Rigidbody == null) m_Rigidbody = GetComponent<Rigidbody>();
            if (m_Collider == null) m_Collider = GetComponent<Collider>();
            if (m_AudioSource == null) m_AudioSource = GetComponent<AudioSource>();
            if (m_AudioSource == null && Application.isPlaying) m_AudioSource = gameObject.AddComponent<AudioSource>();

            m_VisualRoot ??= transform.Find("VisualRoot");
            m_GroundAnchor ??= transform.Find("GroundAnchor");
            m_CastAnchor ??= transform.Find("CastAnchor");
            m_HitAnchor ??= transform.Find("HitAnchor");
        }

        private void EnsureRuntimeVisualHierarchy()
        {
            if (!Application.isPlaying) return;

            m_SourceSpriteRenderer ??= GetComponent<SpriteRenderer>();
            if (m_VisualRoot == null)
            {
                var visual = new GameObject("VisualRoot_Runtime");
                m_VisualRoot = visual.transform;
                m_VisualRoot.SetParent(transform, false);
            }

            m_BillboardSpriteRenderer = m_VisualRoot.GetComponentInChildren<SpriteRenderer>(true);
            if (m_BillboardSpriteRenderer == null && m_SourceSpriteRenderer != null)
            {
                // Rotate around the feet so the sprite and ground shadow share the same anchor.
                var billboard = new GameObject("BillboardSprite_Runtime");
                billboard.layer = m_VisualRoot.gameObject.layer;
                billboard.transform.SetParent(m_VisualRoot, false);
                m_BillboardSpriteRenderer = billboard.AddComponent<SpriteRenderer>();
                CopySpriteRenderer(m_SourceSpriteRenderer, m_BillboardSpriteRenderer);
                if (m_SourceSpriteRenderer.sprite != null)
                {
                    m_BillboardSpriteRenderer.transform.localPosition =
                        Vector3.up * -m_SourceSpriteRenderer.sprite.bounds.min.y;
                }
                m_SourceSpriteRenderer.enabled = false;
            }

            EnsureAnchor(ref m_GroundAnchor, "GroundAnchor", 0f);
            EnsureAnchor(ref m_CastAnchor, "CastAnchor", DefaultCastHeight);
            EnsureAnchor(ref m_HitAnchor, "HitAnchor", DefaultHitHeight);
            m_Renderers = m_VisualRoot.GetComponentsInChildren<Renderer>(true);

            m_GroundShadow ??= new UnitGroundShadowPresenter(m_GroundAnchor);
            m_GroundShadow.Configure(
                (m_UnitData?.VisualRadius ?? 0.5f) * 2f * m_GroundShadowSize,
                m_GroundShadowMinimumScale,
                m_GroundShadowShrinkHeight,
                m_BillboardSpriteRenderer != null ? m_BillboardSpriteRenderer.sortingLayerID : 0,
                m_BillboardSpriteRenderer != null ? m_BillboardSpriteRenderer.sortingOrder - 1 : -1);
            m_GroundShadow.PresentHeight(0f);
        }

        private void EnsureAnchor(ref Transform anchor, string anchorName, float height)
        {
            if (anchor != null) return;
            var anchorObject = new GameObject(anchorName + "_Runtime");
            anchor = anchorObject.transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = Vector3.up * height;
        }

        private static void CopySpriteRenderer(SpriteRenderer source, SpriteRenderer destination)
        {
            destination.sprite = source.sprite;
            destination.sharedMaterials = source.sharedMaterials;
            destination.color = source.color;
            destination.flipX = source.flipX;
            destination.flipY = source.flipY;
            destination.sortingLayerID = source.sortingLayerID;
            destination.sortingOrder = source.sortingOrder;
            destination.maskInteraction = source.maskInteraction;
        }

        private void PlayHitEffect()
        {
            m_HitFlashRemaining = 0.1f;
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                Renderer renderer = m_Renderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(m_MaterialPropertyBlock);
                m_MaterialPropertyBlock.SetFloat(Shader.PropertyToID("_FlashAmount"), 1f);
                renderer.SetPropertyBlock(m_MaterialPropertyBlock);
            }
            PlayConfiguredOrCatalogSfx(m_HitSound, SfxIds.UnitHit);
            if (!IsAttacking && !IsCastingSkill)
                m_AnimationPresenter?.PlayHit();
        }

        private void ResetMaterialFlash()
        {
            if (m_MaterialPropertyBlock == null) return;
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                Renderer renderer = m_Renderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(m_MaterialPropertyBlock);
                m_MaterialPropertyBlock.SetFloat(Shader.PropertyToID("_FlashAmount"), 0f);
                renderer.SetPropertyBlock(m_MaterialPropertyBlock);
            }
        }

        /// <summary>
        /// 유닛의 이동/타겟 방향에 따라 facing 방향을 갱신합니다.
        /// </summary>
        private void UpdateFacingDirection()
        {
            if (IsMoving)
            {
                // 이동 중이면 이동 방향으로 facing (UpdateMovement에서 이미 갱신됨)
                return;
            }

            // 정지 중에는 AI의 현재 타겟 방향 또는 transform.forward를 사용
            Unit target = m_RuntimeAI?.CurrentTarget;
            if (target != null && !target.IsDead && target.gameObject.activeInHierarchy)
            {
                Vector3 toTarget = target.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    m_FacingDirection = toTarget.normalized;
                    return;
                }
            }

            // 기본값: transform.forward 사용
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.0001f)
                m_FacingDirection = fwd.normalized;
        }

        private Vector3 ClampToBattlefield(Vector3 position)
        {
            BattlefieldArea area = BattlefieldArea.Active;

            // 전투 외 Scene이나 단위 테스트에서는 기존 동작을 유지한다.
            if (area == null)
            {
                return position;
            }

            float radius = Mathf.Max(
                0f,
                m_UnitData?.VisualRadius ?? 0.5f);

            return area.ClampPosition(position, radius);
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null || m_AudioSource == null) return;
            m_AudioSource.pitch = 1f;
            m_AudioSource.PlayOneShot(clip);
        }

        private void PlayConfiguredOrCatalogSfx(AudioClip configuredClip, string catalogId)
        {
            if (configuredClip != null && m_AudioSource != null)
            {
                m_AudioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                m_AudioSource.PlayOneShot(configuredClip);
                return;
            }

            SoundManager.Instance?.PlaySfx(catalogId, -1f);
        }

        private void RegisterRuntime()
        {
            if (m_IsRegistered || !m_IsInitialized || IsDead) return;
            BattleSimulation.Register(this);
            m_IsRegistered = true;
        }

        private void UnregisterRuntime()
        {
            if (!m_IsRegistered) return;
            BattleSimulation.Unregister(this);
            m_IsRegistered = false;
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
                SetLayerRecursively(root.GetChild(i), layer);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            CacheComponents();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, m_CurrentStat.attackRange > 0f ? m_CurrentStat.attackRange : 2f);
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(GroundPosition, 0.08f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(CastPosition, 0.08f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(HitPosition, 0.08f);
        }
#endif
    }
}
#endif
