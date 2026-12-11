#if UNITY_6000_0_OR_NEWER
using System;
using System.Threading;
using UnityEngine;
using DG.Tweening;

namespace InTheArena.MainGame
{
    /// <summary>
    /// MainGame 씬의 라운드 전체 흐름을 관리
    /// BettingPhase -> CombatPhase -> ResultPhase 순서로 진행
    /// </summary>
    [DisallowMultipleComponent]
    public class RoundManager : MonoBehaviour
    {
        private const string BettingBgmId = "betting_phase";
        private static readonly string[] BattleBgmIds =
        {
            "battle_phase_1",
            "battle_phase_2",
            "battle_phase_3"
        };

        private static RoundManager _instance;

        /// <summary>
        /// MainGame 씬의 라운드 매니저 싱글톤 인스턴스
        /// 씬 언로드 시 null 반환
        /// </summary>
        public static RoundManager Instance
        {
            get
            {
                if (ReferenceEquals(_instance, null) || _instance == null)
                {
                    return null;
                }
                return _instance;
            }
        }

        [Header("Phase References")]
        [SerializeField] private BettingPhase m_BettingPhase;
        [SerializeField] private CombatPhase m_CombatPhase;
        [SerializeField] private ResultPhase m_ResultPhase;

        [Header("Phase Transition Prototype")]
        [Tooltip("Enable before entering Play Mode to keep the arena visible between round phases.")]
        [SerializeField] private bool m_UseContinuousPhaseTransitions = true;
        public bool UseContinuousPhaseTransitions => m_UseContinuousPhaseTransitions;

        public BettingPhase BettingPhase 
        { 
            get 
            { 
                return m_BettingPhase; 
            } 
        }

        public CombatPhase CombatPhase 
        { 
            get 
            { 
                return m_CombatPhase; 
            } 
        }

        private RoundContext m_Context;
        private StageData m_CurrentStageData;
        private StagePlayerState m_PlayerState;
        private ItemPurchaseUseCoordinator m_ItemPurchaseUseCoordinator;
        private CancellationTokenSource m_RoundCts;
        private int m_CurrentRoundIndex = 0;
        private bool m_IsRoundRunning = false;
        private bool m_HasPlayedStageIntro;
        private RoundPhaseBase m_ActivePhase;

        public RoundContext Context => m_Context;
        public StageData CurrentStageData => m_CurrentStageData;
        public ItemPurchaseUseCoordinator ItemPurchaseUseCoordinator => m_ItemPurchaseUseCoordinator;
        public bool IsRoundRunning => m_IsRoundRunning;
        public int CurrentRoundIndex => m_CurrentRoundIndex;

        private void Awake()
        {
            if (!ReferenceEquals(_instance, null) && _instance != null && _instance != this)
            {
                Debug.LogWarning("[RoundManager] 중복 RoundManager 인스턴스 감지 - 기존 인스턴스 파괴");
                Destroy(gameObject);
                return;
            }

            _instance = this;
            m_Context = new RoundContext();
        }

        /// <summary>
        /// StageManager에서 호출하여 컨텍스트와 스테이지 데이터 초기화
        /// </summary>
        public void InitializeContext(
            RoundContext context,
            StageData stageData,
            StagePlayerState playerState)
        {
            DisposeItemPurchaseUseCoordinator();
            m_Context = context ?? new RoundContext();
            m_CurrentStageData = stageData;
            m_PlayerState = playerState;
            m_Context.InitializeStage(stageData);
            StageBackgroundController.HideBattleBackgrounds();
            CreateItemPurchaseUseCoordinator();
            m_HasPlayedStageIntro = false;

            m_Context.CurrentRound = 1;
            if (m_BettingPhase != null)
            {
                m_BettingPhase.InitializePhase(m_Context);
                m_BettingPhase.PrimeStageOpening(stageData);
            }

            Debug.Log($"[RoundManager] 컨텍스트 초기화 완료 - 스테이지: {stageData?.FullStageName}");
        }

        /// <summary>
        /// 지정된 라운드 실행
        /// </summary>
        public async Awaitable RunRoundAsync(int roundIndex, CancellationToken token)
        {
            if (m_IsRoundRunning)
            {
                return;
            }

            if (m_CurrentStageData == null)
            {
                Debug.LogError("[RoundManager] 스테이지 데이터가 설정되지 않았습니다.");
                return;
            }

            if (roundIndex < 0 || roundIndex >= m_CurrentStageData.RoundDatas.Count)
            {
                Debug.LogError($"[RoundManager] 라운드 인덱스 {roundIndex}가 범위를 벗어났습니다. (최대: {m_CurrentStageData.RoundDatas.Count - 1})");
                return;
            }

            CreateItemPurchaseUseCoordinator();
            m_CurrentRoundIndex = roundIndex;
            m_RoundCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            m_IsRoundRunning = true;
            bool combatToResultFadeNeedsRecovery = false;

            try
            {
                // 1. 라운드 데이터 설정
                SetupRoundData(roundIndex);

                if (UseContinuousPhaseTransitions)
                {
                    await RunContinuousPhasesAsync(m_RoundCts.Token);
                    return;
                }

                // 2. Betting Phase
                Debug.Log($"[RoundManager] Round {roundIndex + 1} - Betting Phase 시작");
                SoundManager.Instance?.PlayBgm(BettingBgmId);
                StageBackgroundController.HideBattleBackgrounds();
                m_ActivePhase = m_BettingPhase;
                m_BettingPhase.InitializePhase(m_Context);
                
                await m_BettingPhase.PreparePhaseAsync(m_RoundCts.Token);
                await ScreenFaderTransition.FadeInAsync(1f, m_RoundCts.Token);
                if (!m_HasPlayedStageIntro)
                {
                    await m_BettingPhase.PlayStageOpeningAsync(m_CurrentStageData, m_RoundCts.Token);
                    m_RoundCts.Token.ThrowIfCancellationRequested();
                    m_HasPlayedStageIntro = true;
                }
                await m_BettingPhase.EnterPhaseAsync(m_RoundCts.Token);
                
                m_RoundCts.Token.ThrowIfCancellationRequested();
                await ScreenFaderTransition.FadeOutAsync(1f, m_RoundCts.Token);
                m_RoundCts.Token.ThrowIfCancellationRequested();

                m_BettingPhase.LockInteractionForCombatPreparation();
                StageBackgroundController.ShowBattleBackgrounds();

                // 3. Combat Phase
                Debug.Log($"[RoundManager] Round {roundIndex + 1} - Combat Phase 시작");

                SoundManager.Instance?.PlayRandomBgm(BattleBgmIds);

                m_CombatPhase.InitializePhase(m_Context);

                try
                {
                    await m_CombatPhase.PreparePhaseAsync(m_RoundCts.Token);
                    m_RoundCts.Token.ThrowIfCancellationRequested();
                }
                catch
                {
                    await m_CombatPhase.ExitPhaseAsync(CancellationToken.None);
                    throw;
                }

                await CleanupActivePhaseAsync();
                m_ActivePhase = m_CombatPhase;
                await ScreenFaderTransition.FadeInAsync(1f, m_RoundCts.Token);
                await m_CombatPhase.EnterPhaseAsync(m_RoundCts.Token);

                m_RoundCts.Token.ThrowIfCancellationRequested();
                combatToResultFadeNeedsRecovery = true;
                await ScreenFaderTransition.FadeOutAsync(0.3f, m_RoundCts.Token);
                m_RoundCts.Token.ThrowIfCancellationRequested();
                var cameraController = InTheArena.Camera.CameraController.Instance;
                if (cameraController != null)
                {
                    await cameraController.SetPhaseAsync(
                        InTheArena.Camera.CameraPhase.Result,
                        m_RoundCts.Token);
                }

                await CleanupActivePhaseAsync();
                m_RoundCts.Token.ThrowIfCancellationRequested();

                // 4. 베팅 정산 - StageSession만 Call을 변경한다.
                SettleRound();

                // 5. Result Phase (표시 전용)
                Debug.Log($"[RoundManager] Round {roundIndex + 1} - Result Phase 시작");
                m_ActivePhase = m_ResultPhase;
                m_ResultPhase.InitializePhase(m_Context);
                
                await m_ResultPhase.PreparePhaseAsync(m_RoundCts.Token);
                await ScreenFaderTransition.FadeInAsync(0.3f, m_RoundCts.Token);
                combatToResultFadeNeedsRecovery = false;
                await m_ResultPhase.EnterPhaseAsync(m_RoundCts.Token);
                
                // 다음 라운드를 위해 화면을 완전히 어둡게 만듭니다.
                await ScreenFaderTransition.FadeOutAsync(1f, m_RoundCts.Token);
                
                await CleanupActivePhaseAsync();
                
                m_Context.IsRoundCompleted = true;
            }
            catch (OperationCanceledException)
            {
                Debug.Log($"[RoundManager] Round {roundIndex + 1} 취소됨");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            finally
            {
                if (combatToResultFadeNeedsRecovery)
                {
                    try
                    {
                        await ScreenFaderTransition.FadeInAsync(0.3f, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                    }
                }

                await CleanupActivePhaseAsync();
                DisposeItemPurchaseUseCoordinator();
                m_IsRoundRunning = false;
                PoolManager.Instance?.ClearRound();
                
                if (m_RoundCts != null)
                {
                    m_RoundCts.Dispose();
                    m_RoundCts = null;
                }
            }
        }

        private async Awaitable CleanupActivePhaseAsync()
        {
            m_ItemPurchaseUseCoordinator?.CancelActiveRequest();
            RoundPhaseBase activePhase = m_ActivePhase;
            m_ActivePhase = null;
            if (activePhase == null)
            {
                return;
            }

            try
            {
                await activePhase.ExitPhaseAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private async Awaitable RunContinuousPhasesAsync(CancellationToken token)
        {
            // The preview owns real combat actors even while Betting is the active phase.
            // Always release them on cancellation, including cancellation during Result.
            m_CombatPhase.InitializePhase(m_Context);
            try
            {
                var viewport = FindFirstObjectByType<InTheArena.Camera.CameraViewportProvider>();
                viewport?.SetPersistentCameraRect(ContinuousPhasePresentation.ArenaViewport);
                StageBackgroundController.ShowBattleBackgrounds();
                SoundManager.Instance?.PlayBgm(BettingBgmId);
                m_ActivePhase = m_BettingPhase;
                m_BettingPhase.InitializePhase(m_Context);
                await m_BettingPhase.PreparePhaseAsync(token);
                await m_CombatPhase.PreparePreviewAsync(token);
                token.ThrowIfCancellationRequested();

                if (!m_HasPlayedStageIntro)
                {
                    // Clear the scene-loading cover only once. Round boundaries never cover the arena.
                    await ScreenFaderTransition.FadeInAsync(0.3f, token);
                    await m_BettingPhase.PlayStageOpeningAsync(m_CurrentStageData, token);
                    m_HasPlayedStageIntro = true;
                }
                else
                {
                    await m_BettingPhase.RevealContinuousPanelAsync(token);
                }
                await m_BettingPhase.EnterPhaseAsync(token);
                token.ThrowIfCancellationRequested();
                m_BettingPhase.LockInteractionForCombatPreparation();
                m_ItemPurchaseUseCoordinator?.CancelActiveRequest();
                await m_BettingPhase.DismissContinuousPanelAsync(token);
                await CleanupActivePhaseAsync();

                SoundManager.Instance?.PlayRandomBgm(BattleBgmIds);
                m_ActivePhase = m_CombatPhase;
                await m_CombatPhase.PreparePhaseAsync(token);
                await m_CombatPhase.EnterPhaseAsync(token);
                token.ThrowIfCancellationRequested();
                m_ItemPurchaseUseCoordinator?.CancelActiveRequest();
                m_CombatPhase.HoldResultPresentation();
                m_ActivePhase = null;
                SettleRound();

                m_ActivePhase = m_ResultPhase;
                m_ResultPhase.InitializePhase(m_Context);
                await m_ResultPhase.PreparePhaseAsync(token);
                await m_ResultPhase.EnterPhaseAsync(token);
                token.ThrowIfCancellationRequested();
                await m_ResultPhase.DismissContinuousPanelAsync(token);
                await CleanupActivePhaseAsync();
                m_Context.IsRoundCompleted = true;
            }
            finally
            {
                await CleanupActivePhaseAsync();
                await m_CombatPhase.ExitPhaseAsync(CancellationToken.None);
            }
        }

        private void SetupRoundData(int roundIndex)
        {
            var roundData = m_CurrentStageData.RoundDatas[roundIndex];
            m_Context.SetRoundData(m_CurrentStageData, roundIndex);

            // 특별 규칙 적용
            ApplyRoundRule(roundData.SpecialRule);
        }

        private void SettleRound()
        {
            if (m_Context.BetTicket == null)
                throw new InvalidOperationException("확정된 베팅 티켓이 없습니다.");
            if (m_Context.CombatResult == null)
                throw new InvalidOperationException("전투 결과 스냅샷이 없습니다.");

            m_Context.Settlement = BetSettlementService.Settle(
                m_Context.BetTicket,
                m_Context.CombatResult);
            m_Context.StageSession.ApplySettlement(m_Context.Settlement);
            m_Context.RecordCompletedRoundSettlement(m_Context.Settlement);

            // 연습 Col의 배당은 연습 세션 안에서만 처리하고 퀘스트 집계에는 남기지 않습니다.
            if (m_Context.IsPractice)
            {
                return;
            }

            EventManager.Instance?.RecordBetSettled(
                m_Context.BetTicket,
                m_Context.CombatResult,
                m_Context.Settlement,
                m_Context.CurrentRound);
        }

        private void ApplyRoundRule(RoundRule rule)
        {
            switch (rule)
            {
                case RoundRule.DoubleDamage:
                    // 모든 유닛 데미지 2배 - Unit에서 처리
                    break;
                case RoundRule.HalfHeal:
                    // 회복량 50% 감소
                    break;
                case RoundRule.NoSkills:
                    // 스킬 사용 불가 - AI/Skill에서 처리
                    break;
                case RoundRule.SpeedUp:
                    // 공격/이동 속도 2배 - Unit 스탯에서 처리
                    break;
                case RoundRule.SuddenDeath:
                    // 체력 1로 설정
                    break;
            }
        }

        /// <summary>
        /// 현재 라운드 강제 종료
        /// </summary>
        public void ForceEndRound()
        {
            m_ItemPurchaseUseCoordinator?.CancelActiveRequest();
            if (m_RoundCts != null)
            {
                m_RoundCts.Cancel();
            }
        }

        /// <summary>씬이 파괴될 때 진행 중인 라운드와 구매 요청을 함께 취소합니다.</summary>
        private void OnDestroy()
        {
            m_RoundCts?.Cancel();
            DisposeItemPurchaseUseCoordinator();
            if (ReferenceEquals(_instance, this))
            {
                _instance = null;
            }
        }

        private void CreateItemPurchaseUseCoordinator()
        {
            if (m_ItemPurchaseUseCoordinator != null || m_Context == null || m_PlayerState == null)
            {
                return;
            }

            // 연습판에서는 아이템 구매·소비를 열지 않습니다. Gold와 보유 아이템은 실전 경로에서만 바뀝니다.
            if (m_CurrentStageData != null && m_CurrentStageData.IsPractice)
            {
                return;
            }

            var service = new ItemPurchaseUseService(m_Context, m_PlayerState);
            m_ItemPurchaseUseCoordinator = new ItemPurchaseUseCoordinator(
                m_Context,
                m_PlayerState,
                service);
        }

        private void DisposeItemPurchaseUseCoordinator()
        {
            if (m_ItemPurchaseUseCoordinator == null)
            {
                return;
            }

            m_ItemPurchaseUseCoordinator.Dispose();
            m_ItemPurchaseUseCoordinator = null;
        }
    }
}
#endif
