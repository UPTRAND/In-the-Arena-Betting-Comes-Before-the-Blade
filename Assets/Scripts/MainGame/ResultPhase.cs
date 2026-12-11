#if UNITY_6000_0_OR_NEWER
using System.Threading;
using DG.Tweening;
using InTheArena.UI;
using UnityEngine;

namespace InTheArena.MainGame
{
    /// <summary>
    /// 확정된 전투/베팅 정산 결과를 표시하고 다음 라운드 진행을 대기합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public class ResultPhase : RoundPhaseBase
    {
        [Header("UI References")]
        [SerializeField] private UI_ResultPhase m_ResultUi;

        [Header("Animation")]
        [SerializeField] private float m_ResultDelay = 1f;

        /// <summary>연습 정산의 완료 저장과 실전 입장 선택 진행 상태입니다.</summary>
        private enum PracticeResultState
        {
            None,
            AwaitingReveal,
            SaveFailed,
            Saved,
            EntryUnavailable
        }

        private AwaitableCompletionSource m_PhaseCompletionSource;
        private PracticeResultState m_PracticeState;
        private bool m_IsWin;
        private int m_RewardCall;
        private BettingPhase m_BettingPhase;
        private RectTransform m_ContinuousPanel;
        private Vector2 m_ContinuousPanelPosition;
        private bool UsesContinuousPresentation => RoundManager.Instance != null &&
            RoundManager.Instance.UseContinuousPhaseTransitions;

#pragma warning disable 1998
        public override async Awaitable PreparePhaseAsync(CancellationToken token)
        {
            InitializeResult();

            if (m_ResultUi == null)
            {
                m_ResultUi = FindFirstObjectByType<UI_ResultPhase>(FindObjectsInactive.Include);
            }

            UnsubscribeEvents();
            SubscribeEvents();

            if (m_ResultUi != null)
            {
                m_ResultUi.Configure(
                    Context.BetTicket,
                    Context.CombatResult,
                    Context.Settlement,
                    Context.CallUnitLabel,
                    Context.CurrentCall);
                if (m_PracticeState == PracticeResultState.AwaitingReveal)
                {
                    m_ResultUi.SetFooter("결과 보기");
                }
                if (!m_ResultUi.BIsOpened) m_ResultUi.Open();
                m_ResultUi.Enable();
                m_ResultUi.Refresh();
                if (UsesContinuousPresentation)
                {
                    m_ContinuousPanel = ContinuousPhasePresentation.GetResultPanel(m_ResultUi.transform);
                    if (m_ContinuousPanel != null)
                        m_ContinuousPanelPosition = m_ContinuousPanel.anchoredPosition;
                }
                if (m_ResultUi.CanvasGroup != null)
                {
                    m_ResultUi.CanvasGroup.alpha = 1f;
                    m_ResultUi.CanvasGroup.blocksRaycasts = true;
                    m_ResultUi.CanvasGroup.interactable = true;
                }
            }
        }
#pragma warning restore 1998

        /// <summary>공개 전에 준비한 완료 객체로 조기 클릭과 취소를 모두 처리합니다.</summary>
        public override async Awaitable EnterPhaseAsync(CancellationToken token)
        {
            if (m_ResultUi != null)
            {
                if (UsesContinuousPresentation)
                    await ContinuousPhasePresentation.SlideAsync(m_ContinuousPanel, m_ContinuousPanelPosition, true, token);
                else
                    await Awaitable.WaitForSecondsAsync(m_ResultDelay, token);
                token.ThrowIfCancellationRequested();

                if (!IsPhaseCompleted)
                {
                    m_ResultUi.PlayResultAnimation();
                }
            }
            else
            {
                Debug.LogWarning("[ResultPhase] UI_ResultPhase 참조가 없어 자동으로 페이즈를 완료합니다.");
                await Awaitable.WaitForSecondsAsync(m_ResultDelay, token);
                if (m_PracticeState == PracticeResultState.AwaitingReveal)
                {
                    CommitPracticeCompletion();
                }
                CompletePhase();
                return;
            }

            AwaitableCompletionSource completion = m_PhaseCompletionSource;

            // 현재 라운드의 대기만 깨워 취소를 관찰하게 합니다.
            void WakeCancelledWait()
            {
                completion.TrySetResult();
            }

            using (token.Register(WakeCancelledWait))
            {
                await completion.Awaitable;
            }
            token.ThrowIfCancellationRequested();
        }

        /// <summary>입력을 공개하기 전에 이번 결과의 완료 상태와 대기를 준비합니다.</summary>
        private void InitializeResult()
        {
            IsPhaseCompleted = false;
            m_PhaseCompletionSource = new AwaitableCompletionSource();
            m_PracticeState = Context != null && Context.IsPractice
                ? PracticeResultState.AwaitingReveal
                : PracticeResultState.None;
            m_IsWin = Context.Settlement != null && Context.Settlement.IsWin;
            m_RewardCall = Context.Settlement != null ? Context.Settlement.PayoutCall : 0;
        }

        private void SubscribeEvents()
        {
            if (m_ResultUi != null)
            {
                m_ResultUi.ContinueClicked += OnContinueClicked;
                m_ResultUi.SecondaryClicked += OnSecondaryClicked;
                m_ResultUi.PayoutRevealCompleted += OnPayoutRevealCompleted;
            }
            m_BettingPhase = FindFirstObjectByType<BettingPhase>(FindObjectsInactive.Include);
        }

        private void UnsubscribeEvents()
        {
            if (m_ResultUi != null)
            {
                m_ResultUi.ContinueClicked -= OnContinueClicked;
                m_ResultUi.SecondaryClicked -= OnSecondaryClicked;
                m_ResultUi.PayoutRevealCompleted -= OnPayoutRevealCompleted;
            }
        }

        /// <summary>최종 지급액이 공개되면 잔액 연출을 재생하고, 연습판이면 이 시점에 완료를 저장합니다.</summary>
        private void OnPayoutRevealCompleted()
        {
            PlayPayoutRewardAnimation();
            if (m_PracticeState == PracticeResultState.AwaitingReveal)
            {
                CommitPracticeCompletion();
            }
        }

        private void PlayPayoutRewardAnimation()
        {
            if (m_BettingPhase == null || Context?.Settlement == null || !Context.Settlement.IsWin || Context.Settlement.PayoutCall <= 0) return;
            int from = Mathf.Max(0, Context.CurrentCall - Context.Settlement.PayoutCall);
            m_BettingPhase.PlayNowColRewardAnimation(m_ResultUi != null ? m_ResultUi.MyResultTransform : null, from, Context.CurrentCall);
        }

        /// <summary>
        /// 승패와 잔액에 관계없이 연습 완료 상태만 영구 저장합니다.
        /// 실패하면 같은 정산 화면에 재시도 버튼을 남깁니다.
        /// </summary>
        private void CommitPracticeCompletion()
        {
            SaveManager save = SaveManager.Instance;
            string error = "SaveManager is unavailable.";
            if (save != null && save.TryCompleteFirstPractice(out error))
            {
                m_PracticeState = PracticeResultState.Saved;
                ShowPracticeEntryChoice();
                return;
            }

            Debug.LogWarning($"[ResultPhase] 연습 완료 저장 실패: {error}");
            m_PracticeState = PracticeResultState.SaveFailed;
            m_ResultUi?.SetFooter(
                "저장 다시 시도",
                null,
                "연습 완료를 저장하지 못했습니다. 다시 시도해 주세요.");
        }

        /// <summary>완료 저장 뒤 실전 입장 비용·목표와 입장 버튼, 로비 복귀 버튼을 보여줍니다.</summary>
        private void ShowPracticeEntryChoice()
        {
            if (m_ResultUi == null) return;

            StageData next = StageManager.Instance != null ? StageManager.Instance.PracticeFollowUpStage : null;
            if (next == null)
            {
                m_ResultUi.SetFooter("로비로", null, "연습 완료! 이제 실전에 입장할 수 있습니다.");
                return;
            }

            m_ResultUi.SetFooter(
                $"레벨 {next.StageNum} 입장",
                "로비로",
                BuildPracticeEntryInfo(next, SaveManager.Instance != null && SaveManager.Instance.HasActiveFreePass));
        }

        /// <summary>실전 입장 비용과 스테이지 목표를 한 줄로 만듭니다.</summary>
        public static string BuildPracticeEntryInfo(StageData next, bool hasActiveFreePass)
        {
            if (next == null) return string.Empty;
            string cost = hasActiveFreePass ? "자유 이용권 적용" : "입장권 1장";
            string targetCall = next.TargetCall.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            return $"연습 완료 · 실전 {cost} · {next.TotalRounds}경기 안에 {targetCall} Col";
        }

        private void OnContinueClicked()
        {
            if (IsPhaseCompleted) return;

            switch (m_PracticeState)
            {
                case PracticeResultState.AwaitingReveal:
                    // 결과 UI가 최종 금액을 공개한 뒤에만 계속을 전달하므로 저장 전에는 닫지 않습니다.
                    return;
                case PracticeResultState.SaveFailed:
                    CommitPracticeCompletion();
                    return;
                case PracticeResultState.Saved:
                    if (StageManager.Instance != null && StageManager.Instance.PracticeFollowUpStage != null &&
                        !StageManager.Instance.TryReservePracticeFollowUp(out _))
                    {
                        // 입장권이 없으면 연습 완료 상태는 유지한 채 로비 복귀만 남깁니다.
                        m_PracticeState = PracticeResultState.EntryUnavailable;
                        SoundManager.Instance?.PlaySfx(SfxIds.ButtonNegative);
                        m_ResultUi?.SetFooter("로비로", null, "입장권이 부족합니다. 로비에서 입장권을 확인해 주세요.");
                        return;
                    }
                    break;
            }

            CompletePhase();
            m_PhaseCompletionSource?.TrySetResult();
        }

        /// <summary>연습 완료 저장 뒤 실전에 입장하지 않고 로비로 돌아갑니다.</summary>
        private void OnSecondaryClicked()
        {
            if (IsPhaseCompleted || m_PracticeState != PracticeResultState.Saved) return;

            CompletePhase();
            m_PhaseCompletionSource?.TrySetResult();
        }

        public int GetRewardCall() => m_RewardCall;
        public bool IsWin() => m_IsWin;

        public async Awaitable DismissContinuousPanelAsync(CancellationToken token)
        {
            if (m_ResultUi?.CanvasGroup != null)
            {
                m_ResultUi.CanvasGroup.interactable = false;
                m_ResultUi.CanvasGroup.blocksRaycasts = false;
            }
            await ContinuousPhasePresentation.SlideAsync(
                m_ContinuousPanel, m_ContinuousPanelPosition, false, token);
        }

        public override async Awaitable ExitPhaseAsync(CancellationToken token)
        {
            UnsubscribeEvents();
            if (m_ContinuousPanel != null)
            {
                m_ContinuousPanel.DOKill();
                m_ContinuousPanel.anchoredPosition = m_ContinuousPanelPosition;
            }

            if (m_ResultUi != null && m_ResultUi.BIsOpened)
            {
                m_ResultUi.CancelResultAnimation();
                if (m_ResultUi.CanvasGroup != null)
                {
                    m_ResultUi.CanvasGroup.DOKill();
                }
                m_ResultUi.Close();
            }

            transform.DOKill();
        }

        private void OnDestroy()
        {
            m_PhaseCompletionSource?.TrySetResult();
            transform.DOKill();
            if (m_ResultUi != null && m_ResultUi.CanvasGroup != null)
                m_ResultUi.CanvasGroup.DOKill();
            UnsubscribeEvents();
        }
    }
}
#endif
