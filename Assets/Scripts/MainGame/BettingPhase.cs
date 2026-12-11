#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using DG.Tweening;
using InTheArena.Unit;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using InTheArena.UI;

namespace InTheArena.MainGame
{
    internal sealed class BettingDraftSpecialPredictionState
    {
        public RemainingTimePrediction? RemainingTime { get; }
        public OddEvenPrediction? OddEven { get; }
        public FirstEliminatedColumnPrediction? FirstEliminatedColumn { get; }
        public SurvivingRowPrediction? SurvivingRow { get; }

        public BettingDraftSpecialPredictionState(RoundBetTicket ticket)
        {
            RemainingTime = ticket?.RemainingTime;
            OddEven = ticket?.OddEven;
            FirstEliminatedColumn = ticket?.FirstEliminatedColumn;
            SurvivingRow = ticket?.SurvivingRow;
        }

        public void Restore(RoundBetTicket ticket)
        {
            if (ticket == null) return;

            ticket.SetRemainingTime(RemainingTime);
            ticket.SetOddEven(OddEven);
            ticket.SetFirstEliminatedColumn(FirstEliminatedColumn);
            ticket.SetSurvivingRow(SurvivingRow);
        }
    }

    [DisallowMultipleComponent]
    public class BettingPhase : RoundPhaseBase
    {
        public const int WagerStepCall = BettingRules.WagerStepCall;
        private const int AdditionalBetBonusCall = BettingRules.AdditionalBetBonusCall;
        private const float DropdownOptionHeight = 65f;
        [Header("Round / Team Info")]
        [SerializeField] private CanvasGroup m_BettingCanvasGroup;
        [SerializeField] private TMP_Text m_RoundText;
        [SerializeField] private TMP_Text m_TeamANameText;
        [SerializeField] private TMP_Text m_TeamAUnitInfoText;
        [SerializeField] private TMP_Text m_TeamBNameText;
        [SerializeField] private TMP_Text m_TeamBUnitInfoText;

        [Header("Wager")]
        [FormerlySerializedAs("m_BetRatioSlider")]
        [SerializeField] private Slider m_WagerSlider;
        [FormerlySerializedAs("m_TeamARatioText")]
        [SerializeField] private TMP_Text m_CurrentCallText;
        [FormerlySerializedAs("m_TeamBRatioText")]
        [SerializeField] private TMP_Text m_WagerCallText;
        [SerializeField] private TMP_Text m_MultiplierText;
        [SerializeField] private TMP_Text m_EstimatedPayoutText;

        [Header("Faction Bet")]
        [SerializeField] private GameObject m_FactionBetRoot;
        [SerializeField] private Button m_RedButton;
        [SerializeField] private Button m_BlueButton;
        [SerializeField] private Button m_DrawButton;
        [SerializeField] private Button m_ClearFactionButton;

        [Header("Special Bets")]
        [SerializeField] private GameObject m_RemainingTimeRoot;
        [SerializeField] private Button[] m_RemainingTimeButtons = new Button[5];
        [SerializeField] private GameObject m_SurvivingSlotsRoot;
        [SerializeField] private Button[] m_SurvivingSlotButtons = new Button[6];
        [SerializeField] private GameObject m_OddEvenRoot;
        [SerializeField] private Button[] m_OddEvenButtons = new Button[2];
        [SerializeField] private GameObject m_FirstEliminatedSlotRoot;
        [SerializeField] private Button[] m_FirstEliminatedSlotButtons = new Button[6];

        [Header("Confirm")]
        [SerializeField] private TMP_Text m_ValidationText;
        [SerializeField] private TMP_Text m_AgreeText;
        [SerializeField] private Button m_ConfirmBetButton;

        [Header("New Betting UI")]
        [SerializeField] private TMP_Dropdown m_WinningTeamDropdown;
        [SerializeField] private TMP_Dropdown m_GameEndTimeDropdown;
        [SerializeField] private TMP_Dropdown m_OddEvenDropdown;
        [SerializeField] private TMP_Dropdown m_FirstAnnihilatedDropdown;
        [SerializeField] private TMP_Dropdown m_SurvivingRowDropdown;
        [SerializeField] private GameObject m_GameEndTimeDropdownRoot;
        [SerializeField] private GameObject m_OddEvenDropdownRoot;
        [SerializeField] private GameObject m_FirstAnnihilatedDropdownRoot;
        [SerializeField] private GameObject m_SurvivingRowDropdownRoot;
        [SerializeField] private Button[] m_RedSurvivingSlotButtons = new Button[6];
        [SerializeField] private TMP_Text[] m_RedSurvivingSlotTexts = new TMP_Text[6];
        [SerializeField] private Image[] m_RedSurvivingSlotImages = new Image[6];
        [SerializeField] private Button[] m_BlueSurvivingSlotButtons = new Button[6];
        [SerializeField] private TMP_Text[] m_BlueSurvivingSlotTexts = new TMP_Text[6];
        [SerializeField] private Image[] m_BlueSurvivingSlotImages = new Image[6];
        [Header("Shared Top Bar")]
        [SerializeField] private TMP_Text m_RoundInfoText;
        [SerializeField] private TMP_Text m_TargetInfoText;
        [SerializeField] private TMP_Text m_NewCurrentCallText;
        [SerializeField] private TMP_Text m_NewMultiplierText;

        [Header("Shared UI References")]
        [SerializeField] private UI_BettingPhase m_BettingUi;
        [SerializeField] private CanvasGroup m_BettingContentCanvasGroup;
        [SerializeField] private UI_StageIntro m_StageIntroUi;
        [SerializeField] private TMP_Text m_NowColInfoText;
        [SerializeField] private Image m_NowColImage;
        [SerializeField] private EventTrigger m_SliderHandlePointerTrigger;
        private Tween m_SliderAttentionTween;
        private Tween m_ConfirmAttentionTween;
        private bool m_SliderTouched;
        private EventTrigger.Entry m_SliderPointerDownEntry;
        private UI_BillWager m_BillWager;
        private PracticeBettingGuide m_PracticeGuide;
        private UI_PracticeGuide m_PracticeGuideView;
        private bool m_PracticeGuideRunning;
        private Tween m_TeamPickAttentionTween;
        private Graphic m_TeamPickAttentionGraphic;
        private Color m_TeamPickAttentionGraphicColor;
        private Graphic m_ConfirmAttentionGraphic;
        private Color m_ConfirmAttentionGraphicColor;
        private bool m_HasConfirmAttentionGraphicColor;

        private static readonly Color AgreeTextColor = Color.black;
        private static readonly Color AgreeWarningColor = new Color(0.783f, 0.084f, 0.070f, 1f);
        private static readonly Color TeamPickAttentionColor = new Color(0.95f, 0.72f, 0.18f, 1f);
        private AwaitableCompletionSource m_PhaseCompletionSource;
        private RoundBetTicket m_DraftTicket;
        private bool m_StageIntroPending;
        private bool m_HasBettingContentRestingPosition;
        private Vector2 m_BettingContentRestingPosition;

        public event Action<ItemData> OnItemUsed;

        // 아이템 상태 트래킹

        private void Awake()
        {
            if (m_StageIntroUi == null)
            {
                m_StageIntroUi = FindAnyObjectByType<UI_StageIntro>(FindObjectsInactive.Include);
            }
            CacheBettingContentRestingPosition();
            SetBettingContentVisible(false);
            RefreshTopBar(null);
        }

        public RoundBetTicket DraftTicket
        {
            get
            {
                return m_DraftTicket;
            }
        }

        public bool CanRerollSpecialBets => m_DraftTicket?.CanSelectSpecialBets == true &&
            Context?.ActiveSpecialBets.Count > 0 && !IsPhaseCompleted && !m_DraftTicket.IsPlaced;
        public event Action OnMainBetChanged;

        public bool UsedAdditionalBetTicket
        {
            get
            {
                return Context != null && Context.RoundItemUsage.HasUsed(ItemType.AdditionalBetTicket);
            }
        }

        public bool UsedInsurance
        {
            get
            {
                return Context != null && Context.RoundItemUsage.HasUsed(ItemType.Insurance);
            }
        }

        /// <summary>판돈 초안을 고칠 수 있는 상태인지 여부입니다. 확정한 뒤에는 고칠 수 없습니다.</summary>
        public bool CanEditWager => Context != null && m_DraftTicket != null &&
            !IsPhaseCompleted && !m_DraftTicket.IsPlaced;

        /// <summary>무료 연습판에서 지금 띄우는 안내 단계입니다. 실전에서는 항상 None입니다.</summary>
        public PracticeGuideStep CurrentPracticeGuideStep =>
            m_PracticeGuide != null ? m_PracticeGuide.CurrentStep : PracticeGuideStep.None;

        /// <summary>지폐 한 장을 더 올릴 수 있는지 여부입니다. 한도는 확정 검증과 같은 보유액 기준입니다.</summary>
        public bool CanAddWagerBill => CanEditWager &&
            BettingRules.CanAddWagerStep(Context.CurrentCall, m_DraftTicket.WagerCall);

        /// <summary>지폐 한 장을 뺄 수 있는지 여부입니다. 최소 판돈에서는 뺄 수 없습니다.</summary>
        public bool CanRemoveWagerBill => CanEditWager &&
            BettingRules.CanRemoveWagerStep(m_DraftTicket.WagerCall);

        /// <summary>
        /// 지폐 한 장만큼 판돈 초안을 올립니다. 초안만 바뀌며 실제 잔액은 확정할 때 한 번 차감됩니다.
        /// 한도에 닿았거나 이미 확정했으면 아무것도 바꾸지 않고 false를 반환합니다.
        /// </summary>
        public bool TryAddWagerBill()
        {
            if (!CanAddWagerBill) return false;
            m_DraftTicket.SetWager(m_DraftTicket.WagerCall + WagerStepCall);
            RefreshWagerInputs();
            NotifyPracticeWagerAdjusted();
            return true;
        }

        /// <summary>지폐 한 장만큼 판돈 초안을 내립니다. 최소 판돈이거나 이미 확정했으면 false를 반환합니다.</summary>
        public bool TryRemoveWagerBill()
        {
            if (!CanRemoveWagerBill) return false;
            m_DraftTicket.SetWager(m_DraftTicket.WagerCall - WagerStepCall);
            RefreshWagerInputs();
            NotifyPracticeWagerAdjusted();
            return true;
        }

        /// <summary>아이템 사용처럼 초안 밖의 조건이 바뀐 뒤 잔액 미리보기를 다시 계산합니다.</summary>
        public void RefreshWagerPreview()
        {
            if (Context == null || m_DraftTicket == null) return;
            RefreshWagerDisplay();
        }

        public override async Awaitable PreparePhaseAsync(CancellationToken token)
        {
            var cameraController = InTheArena.Camera.CameraController.Instance;
            if (cameraController != null && !UsesContinuousPresentation)
            {
                await cameraController.SetPhaseAsync(InTheArena.Camera.CameraPhase.Betting, token);
            }

            InitializePhaseData();
            EnsureSharedTopBar();
            SetupUI();
            SubscribeEvents();

            CanvasGroup canvasGroup = m_BettingCanvasGroup;
            if (canvasGroup != null)
            {
                canvasGroup.gameObject.SetActive(true);
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            ResetBettingContentPosition();
            SetBettingContentVisible(!m_StageIntroPending && !UsesContinuousPresentation);
            SetNowCol(Context.CurrentCall);
        }

        private bool UsesContinuousPresentation => RoundManager.Instance != null &&
            RoundManager.Instance.UseContinuousPhaseTransitions;

        public async Awaitable RevealContinuousPanelAsync(CancellationToken token)
        {
            SetBettingContentVisible(true);
            LockInteractionForCombatPreparation();
            await ContinuousPhasePresentation.SlideAsync(
                m_BettingContentCanvasGroup != null ? m_BettingContentCanvasGroup.transform as RectTransform : null,
                m_BettingContentRestingPosition, true, token);
        }

        public Awaitable DismissContinuousPanelAsync(CancellationToken token) =>
            ContinuousPhasePresentation.SlideAsync(
                m_BettingContentCanvasGroup != null ? m_BettingContentCanvasGroup.transform as RectTransform : null,
                m_BettingContentRestingPosition, false, token);

        public void PrimeStageOpening(StageData stageData)
        {
            m_StageIntroPending = m_StageIntroUi != null;
            CacheBettingContentRestingPosition();
            ResetBettingContentPosition();
            SetBettingContentVisible(false);
            RefreshTopBar(Context);
            m_StageIntroUi?.Prime(stageData);
        }

        public async Awaitable PlayStageOpeningAsync(StageData stageData, CancellationToken token)
        {
            if (!m_StageIntroPending || m_StageIntroUi == null)
            {
                ResetBettingContentPosition();
                SetBettingContentVisible(true);
                return;
            }

            try
            {
                await m_StageIntroUi.PlayAsync(stageData, token);
                token.ThrowIfCancellationRequested();
                await RevealBettingContentFromBottomAsync(token);
                token.ThrowIfCancellationRequested();
                m_StageIntroPending = false;
            }
            finally
            {
                m_StageIntroUi.ReleaseAfterBettingReveal();
            }
        }

        public void LockInteractionForCombatPreparation()
        {
            CanvasGroup root = m_BettingCanvasGroup;
            if (root != null)
            {
                root.interactable = false;
                root.blocksRaycasts = false;
            }

            if (m_BettingContentCanvasGroup != null)
            {
                m_BettingContentCanvasGroup.interactable = false;
                m_BettingContentCanvasGroup.blocksRaycasts = false;
            }
        }

        public override async Awaitable EnterPhaseAsync(CancellationToken token)
        {
            CanvasGroup canvasGroup = m_BettingCanvasGroup;
            if (canvasGroup != null)
            {
                canvasGroup.DOKill();
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            m_PhaseCompletionSource = new AwaitableCompletionSource();
            if (m_PracticeGuide != null)
            {
                // 연습판에서는 안내 단계에 맞춰 강조할 곳을 옮기므로 지갑을 처음부터 흔들지 않습니다.
                m_PracticeGuideRunning = true;
                RefreshPracticeGuide();
            }
            else
            {
                StartSliderAttention();
            }
            using (token.Register(() => m_PhaseCompletionSource?.TrySetResult()))
            {
                await m_PhaseCompletionSource.Awaitable;
            }
            token.ThrowIfCancellationRequested();
        }

        private void InitializePhaseData()
        {
            IsPhaseCompleted = false;
            Context.AssignUnitsForBetting();
            PrewarmConfirmedPools(Context.TeamAUnitDatas, Context.TeamBUnitDatas);
            m_DraftTicket = new RoundBetTicket();
            m_DraftTicket.SetWager(WagerStepCall);
            ResetPracticeGuide();
        }

        /// <summary>한 줄 안내는 무료 연습판에서만 띄웁니다. 배팅 화면을 준비할 때마다 첫 단계부터 다시 시작합니다.</summary>
        private void ResetPracticeGuide()
        {
            m_PracticeGuide = Context != null && Context.IsPractice ? new PracticeBettingGuide() : null;
            m_PracticeGuideRunning = false;
        }

        private static void PrewarmConfirmedPools(List<UnitData> red, List<UnitData> blue)
        {
            var counts = new Dictionary<UnitData, int>();
            CountUnits(red, counts);
            CountUnits(blue, counts);

            PoolManager manager = PoolManager.Require();
            var projectileCounts = new Dictionary<GameObject, int>();
            var projectilePrefabs = new List<GameObject>(4);
            foreach (KeyValuePair<UnitData, int> pair in counts)
            {
                manager.Units.Prewarm(pair.Key, pair.Value);
                CountProjectiles(projectileCounts, projectilePrefabs, pair.Key, pair.Value);
            }
            foreach (KeyValuePair<GameObject, int> pair in projectileCounts)
            {
                manager.Projectiles.Prewarm(pair.Key, Mathf.Clamp(pair.Value * 2, 16, 128));
            }
        }

        private static void CountUnits(List<UnitData> units, Dictionary<UnitData, int> counts)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                UnitData data = units[i];
                if (data == null) continue;
                counts.TryGetValue(data, out int count);
                counts[data] = count + 1;
            }
        }

        private static void CountProjectiles(Dictionary<GameObject, int> counts, List<GameObject> projectilePrefabs, UnitData unitData, int unitCount)
        {
            projectilePrefabs.Clear();
            if (unitData?.BasicAttackData != null)
            {
                unitData.BasicAttackData.CollectProjectilePrefabs(projectilePrefabs);
            }
            AddProjectileCounts(counts, projectilePrefabs, unitCount);

            IReadOnlyList<SkillData> skills = unitData?.SkillDatas;
            if (skills == null) return;

            for (int i = 0; i < skills.Count; i++)
            {
                SkillData skill = skills[i];
                if (skill == null) continue;
                projectilePrefabs.Clear();
                skill.CollectProjectilePrefabs(projectilePrefabs);
                AddProjectileCounts(counts, projectilePrefabs, unitCount);
            }
        }

        private static void AddProjectileCounts(Dictionary<GameObject, int> counts, List<GameObject> projectilePrefabs, int unitCount)
        {
            for (int i = 0; i < projectilePrefabs.Count; i++)
            {
                GameObject prefab = projectilePrefabs[i];
                if (prefab == null) continue;
                counts.TryGetValue(prefab, out int current);
                counts[prefab] = current + unitCount;
            }
        }

        private void SetupUI()
        {
            if (m_RoundText != null) m_RoundText.text = $"Round {Context.CurrentRound}";
            if (m_TeamANameText != null) m_TeamANameText.text = "Red Team";
            if (m_TeamBNameText != null) m_TeamBNameText.text = "Blue Team";

            UI_BillWager billWager = ResolveBillWager();
            if (m_WagerSlider != null)
            {
                m_WagerSlider.wholeNumbers = true;
                m_WagerSlider.minValue = 1f;
                m_WagerSlider.maxValue = Mathf.Max(1, GetMaximumWagerCall() / WagerStepCall);
                m_WagerSlider.SetValueWithoutNotify(m_DraftTicket.WagerCall / WagerStepCall);
                // 지폐 입력이 있으면 같은 판돈을 두 군데서 고치지 않도록 슬라이더를 숨깁니다.
                m_WagerSlider.gameObject.SetActive(billWager == null);
            }

            if (billWager != null)
            {
                billWager.gameObject.SetActive(true);
                billWager.ResetVisuals();
            }

            if (m_ConfirmBetButton != null)
            {
                m_ConfirmBetButton.transform.DOKill();
                m_ConfirmBetButton.transform.localScale = Vector3.one;
            }

            SetupNewUi();

            StageData stageData = Context.CurrentStageData;
            SetActive(m_FactionBetRoot, stageData != null && stageData.EnableFactionBet);
            RefreshSpecialBetAvailability();
            UpdateSurvivingSlotAvailability();
            RefreshUnitSlotTexts();
            RefreshBetSummary();
            RefreshPracticeGuide();
        }

        private void SetupNewUi()
        {
            RefreshTopBar(Context);
            EnsureSurvivingRowDropdown();

            SetOptions(m_WinningTeamDropdown, "미선택", "레드", "블루", "무승부");
            SetOptions(m_GameEndTimeDropdown, "미선택", "0~5초", "5~10초", "10~15초", "15~20초", "20초 이상");
            SetOptions(m_OddEvenDropdown, "미선택", "홀", "짝");
            SetOptions(m_FirstAnnihilatedDropdown, "미선택", "전열", "후열");
            SetOptions(m_SurvivingRowDropdown, "미선택", "1행", "2행", "3행");
        }

        private void EnsureSurvivingRowDropdown()
        {
            // UI_BettingPhase serializes this reference. Do not clone or search a dropdown at runtime.
        }

        private static void SetOptions(TMP_Dropdown dropdown, params string[] options)
        {
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(0);
            ConfigureDropdownLayout(dropdown, options.Length);
        }

        public void RefreshTopBar(RoundContext context)
        {
            if (m_RoundInfoText != null)
            {
                m_RoundInfoText.text = context != null
                    ? $"{context.CurrentRound} / {context.MaxRounds}"
                    : "- / -";
            }

            if (m_TargetInfoText != null)
            {
                m_TargetInfoText.text = context == null
                    ? "- Col"
                    : context.IsPractice
                        ? "연습"
                        : FormatCol(context.TargetCall);
            }
        }

        private static void ConfigureDropdownLayout(TMP_Dropdown dropdown, int optionCount)
        {
            RectTransform template = dropdown.template;
            if (template == null) return;

            float height = Mathf.Max(1, optionCount) * DropdownOptionHeight;
            template.anchorMin = new Vector2(0.5f, 0f);
            template.anchorMax = new Vector2(0.5f, 0f);
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = Vector2.zero;
            template.sizeDelta = new Vector2(dropdown.GetComponent<RectTransform>().rect.width, height);

            ScrollRect scrollRect = template.GetComponent<ScrollRect>();
            if (scrollRect == null) return;

            scrollRect.horizontal = false;
            scrollRect.vertical = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            RectTransform viewport = scrollRect.viewport;
            if (viewport != null)
            {
                viewport.anchorMin = Vector2.zero;
                viewport.anchorMax = Vector2.one;
                viewport.offsetMin = Vector2.zero;
                viewport.offsetMax = Vector2.zero;
            }

            RectTransform content = scrollRect.content;
            if (content == null) return;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, height);
        }

        private bool HasSpecial(SpecialBetType type)
        {
            return Context != null && Context.ActiveSpecialBets.Contains(type);
        }

        private void RefreshSpecialBetAvailability()
        {
            SetActive(m_RemainingTimeRoot, HasSpecial(SpecialBetType.RemainingTime));
            SetActive(m_GameEndTimeDropdownRoot, HasSpecial(SpecialBetType.RemainingTime));
            SetActive(m_SurvivingSlotsRoot, HasSpecial(SpecialBetType.SurvivingRow));
            SetActive(m_SurvivingRowDropdownRoot, HasSpecial(SpecialBetType.SurvivingRow));
            SetActive(m_OddEvenRoot, HasSpecial(SpecialBetType.OddEven));
            SetActive(m_OddEvenDropdownRoot, HasSpecial(SpecialBetType.OddEven));
            SetActive(m_FirstEliminatedSlotRoot, HasSpecial(SpecialBetType.FirstEliminatedColumn));
            SetActive(m_FirstAnnihilatedDropdownRoot, HasSpecial(SpecialBetType.FirstEliminatedColumn));
            bool enabled = m_DraftTicket?.CanSelectSpecialBets == true;
            foreach (TMP_Dropdown dropdown in new[] { m_GameEndTimeDropdown, m_SurvivingRowDropdown, m_OddEvenDropdown, m_FirstAnnihilatedDropdown })
                if (dropdown != null) dropdown.interactable = enabled;
            SetButtonsInteractable(m_RemainingTimeButtons, enabled);
            SetButtonsInteractable(m_OddEvenButtons, enabled);
            for (int i = 0; i < m_FirstEliminatedSlotButtons.Length; i++)
            {
                Button button = m_FirstEliminatedSlotButtons[i];
                if (button != null)
                {
                    bool sameTeam = m_DraftTicket != null && (i < 2 ? Team.Red : Team.Blue) == m_DraftTicket.BettingTeam;
                    button.interactable = enabled && sameTeam;
                    button.gameObject.SetActive(sameTeam);
                }
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null) target.SetActive(active);
        }

        private void SubscribeEvents()
        {
            if (m_WagerSlider != null) m_WagerSlider.onValueChanged.AddListener(OnWagerChanged);
            if (m_SliderHandlePointerTrigger != null && m_SliderPointerDownEntry == null)
            {
                m_SliderHandlePointerTrigger.triggers ??= new List<EventTrigger.Entry>();
                m_SliderPointerDownEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                m_SliderPointerDownEntry.callback.AddListener(_ => StopSliderAttention());
                m_SliderHandlePointerTrigger.triggers.Add(m_SliderPointerDownEntry);
            }
            UI_BillWager billWager = ResolveBillWager();
            if (billWager != null)
            {
                // 준비 단계가 겹쳐 불려도 한 번 누르기가 두 번 세지지 않도록 다시 붙이기 전에 뗍니다.
                billWager.AddRequested -= OnBillAddRequested;
                billWager.RemoveRequested -= OnBillRemoveRequested;
                billWager.AddRequested += OnBillAddRequested;
                billWager.RemoveRequested += OnBillRemoveRequested;
            }
            if (m_WinningTeamDropdown != null) m_WinningTeamDropdown.onValueChanged.AddListener(OnWinningTeamChanged);
            if (m_GameEndTimeDropdown != null) m_GameEndTimeDropdown.onValueChanged.AddListener(OnGameEndTimeChanged);
            if (m_OddEvenDropdown != null) m_OddEvenDropdown.onValueChanged.AddListener(OnOddEvenChanged);
            if (m_FirstAnnihilatedDropdown != null) m_FirstAnnihilatedDropdown.onValueChanged.AddListener(OnFirstAnnihilatedChanged);
            if (m_SurvivingRowDropdown != null) m_SurvivingRowDropdown.onValueChanged.AddListener(OnSurvivingRowChanged);
            AddClick(m_RedButton, () => SetFaction(FactionPrediction.Red));
            AddClick(m_BlueButton, () => SetFaction(FactionPrediction.Blue));
            AddClick(m_DrawButton, () => SetFaction(FactionPrediction.Draw));
            AddClick(m_ClearFactionButton, () => SetFaction(FactionPrediction.NotSelected));

            for (int i = 0; i < m_RemainingTimeButtons.Length; i++)
            {
                int index = i;
                AddClick(m_RemainingTimeButtons[i], () => ToggleRemainingTime((RemainingTimePrediction)index));
            }
            for (int i = 0; i < m_OddEvenButtons.Length; i++)
            {
                int index = i;
                AddClick(m_OddEvenButtons[i], () => ToggleOddEven((OddEvenPrediction)index));
            }
            for (int i = 0; i < Mathf.Min(4, m_FirstEliminatedSlotButtons.Length); i++)
            {
                FirstEliminatedColumnPrediction prediction = (FirstEliminatedColumnPrediction)i;
                AddClick(m_FirstEliminatedSlotButtons[i], () => ToggleFirstEliminatedColumn(prediction));
            }
            if (m_ConfirmBetButton != null) m_ConfirmBetButton.onClick.AddListener(OnConfirmBetClicked);
        }

        private static void AddClick(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        private void UnsubscribeEvents()
        {
            if (m_WagerSlider != null) m_WagerSlider.onValueChanged.RemoveAllListeners();
            if (m_SliderHandlePointerTrigger != null && m_SliderPointerDownEntry != null)
            {
                m_SliderHandlePointerTrigger.triggers.Remove(m_SliderPointerDownEntry);
                m_SliderPointerDownEntry = null;
            }
            if (m_BillWager != null)
            {
                m_BillWager.AddRequested -= OnBillAddRequested;
                m_BillWager.RemoveRequested -= OnBillRemoveRequested;
            }
            if (m_WinningTeamDropdown != null) m_WinningTeamDropdown.onValueChanged.RemoveListener(OnWinningTeamChanged);
            if (m_GameEndTimeDropdown != null) m_GameEndTimeDropdown.onValueChanged.RemoveListener(OnGameEndTimeChanged);
            if (m_OddEvenDropdown != null) m_OddEvenDropdown.onValueChanged.RemoveListener(OnOddEvenChanged);
            if (m_FirstAnnihilatedDropdown != null) m_FirstAnnihilatedDropdown.onValueChanged.RemoveListener(OnFirstAnnihilatedChanged);
            if (m_SurvivingRowDropdown != null) m_SurvivingRowDropdown.onValueChanged.RemoveListener(OnSurvivingRowChanged);
            RemoveClicks(m_RedButton, m_BlueButton, m_DrawButton, m_ClearFactionButton, m_ConfirmBetButton);
            RemoveClicks(m_RemainingTimeButtons);
            RemoveClicks(m_OddEvenButtons);
            RemoveClicks(m_FirstEliminatedSlotButtons);
            RemoveClicks(m_SurvivingSlotButtons);
        }

        private static void RemoveClicks(params Button[] buttons)
        {
            if (buttons == null) return;
            foreach (Button button in buttons)
            {
                if (button != null) button.onClick.RemoveAllListeners();
            }
        }

        private void OnWagerChanged(float value)
        {
            if (!CanEditWager) return;
            int steps = Mathf.Clamp(Mathf.RoundToInt(value), 1, GetMaximumWagerCall() / WagerStepCall);
            if (m_DraftTicket.WagerCall == steps * WagerStepCall) return;
            m_DraftTicket.SetWager(steps * WagerStepCall);
            RefreshWagerDisplay();
            NotifyPracticeWagerAdjusted();
        }

        private void OnBillAddRequested()
        {
            StopSliderAttention();
            if (!TryAddWagerBill()) return;
            PlaySelectionSfx(true);
            if (m_BillWager != null) m_BillWager.PlayBillMove(true);
        }

        private void OnBillRemoveRequested()
        {
            StopSliderAttention();
            if (!TryRemoveWagerBill()) return;
            PlaySelectionSfx(false);
            if (m_BillWager != null) m_BillWager.PlayBillMove(false);
        }

        /// <summary>지폐 입력 뷰를 찾습니다. 프리팹이 직렬화한 참조를 먼저 쓰고, 없으면 자식에서 찾습니다.</summary>
        private UI_BillWager ResolveBillWager()
        {
            if (m_BillWager != null) return m_BillWager;
            if (m_BettingUi != null) m_BillWager = m_BettingUi.BillWager;
            if (m_BillWager == null) m_BillWager = GetComponentInChildren<UI_BillWager>(true);
            return m_BillWager;
        }

        /// <summary>판돈 초안이 바뀐 직후 슬라이더와 금액 표시를 같은 값으로 맞춥니다.</summary>
        private void RefreshWagerInputs()
        {
            if (m_WagerSlider != null) m_WagerSlider.SetValueWithoutNotify(m_DraftTicket.WagerCall / WagerStepCall);
            RefreshWagerDisplay();
        }

        private void OnWinningTeamChanged(int value) => SetFaction(value switch
        {
            1 => FactionPrediction.Red,
            2 => FactionPrediction.Blue,
            3 => FactionPrediction.Draw,
            _ => FactionPrediction.NotSelected
        });

        private void OnGameEndTimeChanged(int value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            m_DraftTicket.SetRemainingTime(value == 0 ? null : (RemainingTimePrediction)(value - 1));
            PlaySelectionSfx(value != 0);
            RefreshBetSummary();
        }

        private void OnOddEvenChanged(int value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            m_DraftTicket.SetOddEven(value == 0 ? null : (OddEvenPrediction)(value - 1));
            PlaySelectionSfx(value != 0);
            RefreshBetSummary();
        }

        private void OnFirstAnnihilatedChanged(int value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            m_DraftTicket.SetFirstEliminatedColumn(
                value == 0 ? null : (FirstEliminatedColumnPrediction?)(value - 1 + (m_DraftTicket.BettingTeam == Team.Blue ? 2 : 0)));
            PlaySelectionSfx(value != 0);
            RefreshBetSummary();
        }

        private void OnSurvivingRowChanged(int value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            m_DraftTicket.SetSurvivingRow(value == 0 ? null : (SurvivingRowPrediction?)(value - 1 + (m_DraftTicket.BettingTeam == Team.Blue ? 3 : 0)));
            PlaySelectionSfx(value != 0);
            RefreshBetSummary();
        }

        private void SetFaction(FactionPrediction prediction)
        {
            m_DraftTicket.SetFaction(prediction);
            RefreshSpecialBetAvailability();
            OnMainBetChanged?.Invoke();
            PlaySelectionSfx(prediction != FactionPrediction.NotSelected);
            RefreshBetSummary();
            if (m_PracticeGuide != null)
            {
                // 무승부로 바꾸면 배수 문구도 달라지므로 단계가 그대로여도 다시 그립니다.
                m_PracticeGuide.SetTeamPicked(prediction != FactionPrediction.NotSelected);
                RefreshPracticeGuide();
            }
        }

        private void ToggleRemainingTime(RemainingTimePrediction value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            bool selected = m_DraftTicket.RemainingTime != value;
            m_DraftTicket.SetRemainingTime(selected ? value : null);
            PlaySelectionSfx(selected);
            RefreshBetSummary();
        }

        private void ToggleOddEven(OddEvenPrediction value)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            bool selected = m_DraftTicket.OddEven != value;
            m_DraftTicket.SetOddEven(selected ? value : null);
            PlaySelectionSfx(selected);
            RefreshBetSummary();
        }

        private void ToggleFirstEliminatedColumn(FirstEliminatedColumnPrediction prediction)
        {
            if (!m_DraftTicket.CanSelectSpecialBets) return;
            bool selected = m_DraftTicket.FirstEliminatedColumn != prediction;
            m_DraftTicket.SetFirstEliminatedColumn(selected ? prediction : null);
            PlaySelectionSfx(selected);
            RefreshBetSummary();
        }

        private static void PlaySelectionSfx(bool selected)
        {
            SoundManager.Instance?.PlaySfx(
                selected ? SfxIds.ButtonPositive : SfxIds.ButtonNegative);
        }

        private void UpdateSurvivingSlotAvailability()
        {
            SetButtonsInteractable(m_SurvivingSlotButtons, false);
            SetButtonsInteractable(m_RedSurvivingSlotButtons, false);
            SetButtonsInteractable(m_BlueSurvivingSlotButtons, false);
        }

        private static void SetButtonsInteractable(Button[] buttons, bool interactable)
        {
            foreach (Button button in buttons)
            {
                if (button == null) continue;
                if (!interactable) button.transition = Selectable.Transition.None;
                button.interactable = interactable;
            }
        }

        private void RefreshUnitSlotTexts()
        {
            SetUnitSlots(m_RedSurvivingSlotTexts, m_RedSurvivingSlotImages, Context.TeamADeployments, Team.Red);
            SetUnitSlots(m_BlueSurvivingSlotTexts, m_BlueSurvivingSlotImages, Context.TeamBDeployments, Team.Blue);
        }

        private static void SetUnitSlots(TMP_Text[] texts, Image[] images, List<TeamUnitDeployment> deployments, Team team)
        {
            for (int i = 0; i < texts.Length; i++)
            {
                TeamUnitDeployment deployment = deployments.Find(item => item.CellIndex == i);
                UnitData representative = deployment?.Units?.Find(unit => unit != null);
                int count = deployment?.Units?.Count ?? 0;

                if (texts[i] != null)
                {
                    texts[i].gameObject.SetActive(count > 0);
                    texts[i].text = count > 0 ? $"×{count}" : string.Empty;
                }

                if (images == null || i >= images.Length || images[i] == null) continue;
                Sprite portrait = representative?.GetPortrait(team);
                images[i].gameObject.SetActive(portrait != null);
                images[i].sprite = portrait;
            }
        }

        private void RefreshBetSummary()
        {
            RefreshSelectionVisuals();
            int wager = SyncDraftWagerToLimit();
            if (m_WagerSlider != null) m_WagerSlider.SetValueWithoutNotify(wager / WagerStepCall);
            RefreshWagerDisplay();
        }

        /// <summary>
        /// 초안 판돈을 최소 판돈과 보유액 한도 안으로 맞춥니다.
        /// 확정한 티켓은 금액을 고칠 수 없으므로 그대로 둡니다.
        /// </summary>
        private int SyncDraftWagerToLimit()
        {
            int wager = m_DraftTicket.WagerCall;
            if (m_DraftTicket.IsPlaced) return wager;

            int clamped = Mathf.Clamp(wager, WagerStepCall, GetMaximumWagerCall());
            if (clamped != wager) m_DraftTicket.SetWager(clamped);
            return clamped;
        }

        private void RefreshWagerDisplay()
        {
            int wager = SyncDraftWagerToLimit();
            bool hasAdditionalBet = Context.RoundItemUsage.HasUsed(ItemType.AdditionalBetTicket);
            bool hasInsurance = Context.RoundItemUsage.HasUsed(ItemType.Insurance);
            // 확정한 뒤에는 원금이 이미 빠져 있으므로 확정 전 보유액으로 되돌려 같은 미리보기를 유지합니다.
            int ownedCall = m_DraftTicket.IsPlaced ? Context.CurrentCall + wager : Context.CurrentCall;
            WagerPreview preview = WagerPreview.Create(ownedCall, m_DraftTicket, hasAdditionalBet, hasInsurance);

            if (m_CurrentCallText != null) m_CurrentCallText.text = FormatCol(preview.RemainingCall);
            SetNowCol(Context.CurrentCall);
            if (m_WagerCallText != null) m_WagerCallText.text = FormatCol(wager);

            // 새 배팅 화면은 확정 도장에 팀과 금액을 적고, 배당은 아래 미리보기 줄에서 보여줍니다.
            if (m_NewMultiplierText != null)
            {
                m_NewMultiplierText.text = BuildConfirmLabel(m_DraftTicket.Faction, wager);
            }
            if (m_MultiplierText != null && m_MultiplierText != m_NewMultiplierText)
            {
                m_MultiplierText.text = m_DraftTicket.Multiplier > 0
                    ? $"×{m_DraftTicket.Multiplier}"
                    : "확인";
            }
            if (m_EstimatedPayoutText != null) m_EstimatedPayoutText.text = FormatCol(preview.WinPayoutCall);

            bool valid = CanEditWager &&
                m_DraftTicket.Validate(Context.CurrentStageData, Context, Context.CurrentCall, out _);
            if (m_ConfirmBetButton != null) m_ConfirmBetButton.interactable = valid;
            RefreshConfirmAttention(valid);
            RefreshBillWagerView();
            if (m_ValidationText != null)
            {
                m_ValidationText.text = string.Empty;
                m_ValidationText.gameObject.SetActive(false);
            }

            if (m_AgreeText != null)
            {
                bool hasSelection = m_DraftTicket.Faction != FactionPrediction.NotSelected;
                bool canAfford = ownedCall >= WagerStepCall;
                m_AgreeText.text = !canAfford
                    ? $"보유 Col이 {FormatCol(WagerStepCall)}보다 적어\n배팅할 수 없습니다."
                    : !hasSelection
                        ? "필수 메인 베팅에서\n레드·블루·무승부를\n선택해 주세요."
                        : BuildWagerSummary(
                            m_DraftTicket.Faction,
                            Mathf.Max(0, m_DraftTicket.SelectedCategoryCount - 1),
                            preview,
                            hasAdditionalBet,
                            hasInsurance,
                            BuildGoalLine(Context.IsPractice, Context.CurrentRound, Context.MaxRounds, Context.TargetCall));
                m_AgreeText.color = hasSelection && canAfford ? AgreeTextColor : AgreeWarningColor;
            }
        }

        /// <summary>지폐 지갑과 배팅표에 현재 초안과 버튼 한도를 그립니다.</summary>
        private void RefreshBillWagerView()
        {
            if (m_BillWager == null || m_DraftTicket == null) return;
            m_BillWager.Render(new BillWagerViewState(
                m_DraftTicket.WagerCall,
                WagerStepCall,
                CanAddWagerBill,
                CanRemoveWagerBill));
        }

        /// <summary>금액을 천 단위 구분과 Col 단위로 표기합니다.</summary>
        internal static string FormatCol(int value)
        {
            return $"{Mathf.Max(0, value).ToString("N0", CultureInfo.InvariantCulture)} Col";
        }

        /// <summary>
        /// 확정 도장에 적는 문구입니다. 무엇에 얼마를 거는지 그대로 읽히게 하고,
        /// 도장 테두리 안에 들어오도록 팀·금액·동작을 한 줄씩 나눕니다.
        /// </summary>
        internal static string BuildConfirmLabel(FactionPrediction faction, int wagerCall)
        {
            string target = faction switch
            {
                FactionPrediction.Red => "레드에",
                FactionPrediction.Blue => "블루에",
                FactionPrediction.Draw => "무승부에",
                _ => null
            };
            return target == null ? "확인" : $"{target}\n{FormatCol(wagerCall)}\n걸기";
        }

        /// <summary>
        /// 확정 전에 보여주는 정산 미리보기입니다. 서브 배팅을 고르면 모두 맞혀야 지급되고,
        /// 추가 배팅권은 적중 지급에, 보험은 빗나갔을 때의 환급에 반영됩니다.
        /// </summary>
        internal static string BuildWagerSummary(
            FactionPrediction faction,
            int subBetCount,
            WagerPreview preview,
            bool hasAdditionalBet,
            bool hasInsurance,
            string goalLine)
        {
            string condition = faction == FactionPrediction.Draw
                ? "무승부면"
                : subBetCount > 0 ? "모두 맞히면" : "맞히면";
            string multiplier = hasAdditionalBet
                ? $"×{preview.Multiplier}(+{BettingRules.AdditionalBetBonusCall})"
                : $"×{preview.Multiplier}";
            string win = $"{condition} {multiplier} · 잔액 {FormatCol(preview.BalanceIfWin)}";
            string loss = hasInsurance
                ? $"빗나가도 잔액 {FormatCol(preview.BalanceIfLoss)} (보험)"
                : $"빗나가면 잔액 {FormatCol(preview.BalanceIfLoss)}";
            return string.IsNullOrEmpty(goalLine)
                ? $"{win}\n{loss}"
                : $"{win}\n{loss}\n<size=80%>{goalLine}</size>";
        }

        /// <summary>실전에서 판돈을 정할 때 함께 보는 남은 경기 수와 목표 금액입니다. 연습에서는 비웁니다.</summary>
        internal static string BuildGoalLine(bool isPractice, int currentRound, int maxRounds, int targetCall)
        {
            if (isPractice) return string.Empty;
            // 지금 고르는 경기도 아직 치르지 않았으므로 남은 경기에 포함합니다.
            int remainingRounds = Mathf.Max(1, maxRounds - currentRound + 1);
            string rounds = remainingRounds <= 1 ? "마지막 경기" : $"남은 경기 {remainingRounds}";
            return $"{rounds} · 목표 {FormatCol(targetCall)}";
        }

        private int GetMaximumWagerCall()
        {
            int roundedCall = Mathf.FloorToInt(Mathf.Max(0, Context?.CurrentCall ?? 0) / (float)WagerStepCall) * WagerStepCall;
            return Mathf.Max(WagerStepCall, roundedCall);
        }

        private void RefreshSelectionVisuals()
        {
            SetSelected(m_RedButton, m_DraftTicket.Faction == FactionPrediction.Red);
            SetSelected(m_BlueButton, m_DraftTicket.Faction == FactionPrediction.Blue);
            SetSelected(m_DrawButton, m_DraftTicket.Faction == FactionPrediction.Draw);
            if (m_WinningTeamDropdown != null) m_WinningTeamDropdown.SetValueWithoutNotify(m_DraftTicket.Faction switch
            {
                FactionPrediction.Red => 1,
                FactionPrediction.Blue => 2,
                FactionPrediction.Draw => 3,
                _ => 0
            });
            if (m_GameEndTimeDropdown != null) m_GameEndTimeDropdown.SetValueWithoutNotify(m_DraftTicket.RemainingTime.HasValue ? (int)m_DraftTicket.RemainingTime.Value + 1 : 0);
            if (m_OddEvenDropdown != null) m_OddEvenDropdown.SetValueWithoutNotify(m_DraftTicket.OddEven.HasValue ? (int)m_DraftTicket.OddEven.Value + 1 : 0);
            if (m_FirstAnnihilatedDropdown != null) m_FirstAnnihilatedDropdown.SetValueWithoutNotify(
                m_DraftTicket.FirstEliminatedColumn.HasValue ? (int)m_DraftTicket.FirstEliminatedColumn.Value % 2 + 1 : 0);
            if (m_SurvivingRowDropdown != null) m_SurvivingRowDropdown.SetValueWithoutNotify(
                m_DraftTicket.SurvivingRow.HasValue ? (int)m_DraftTicket.SurvivingRow.Value % 3 + 1 : 0);

            for (int i = 0; i < m_RemainingTimeButtons.Length; i++)
                SetSelected(m_RemainingTimeButtons[i], m_DraftTicket.RemainingTime == (RemainingTimePrediction)i);
            for (int i = 0; i < m_OddEvenButtons.Length; i++)
                SetSelected(m_OddEvenButtons[i], m_DraftTicket.OddEven == (OddEvenPrediction)i);
            for (int i = 0; i < m_FirstEliminatedSlotButtons.Length; i++)
                SetSelected(m_FirstEliminatedSlotButtons[i], i < 4 && m_DraftTicket.FirstEliminatedColumn == (FirstEliminatedColumnPrediction)i);
        }

        private static void SetSelected(Button button, bool selected)
        {
            if (button == null || button.image == null) return;
            button.image.color = selected
                ? new Color(0.95f, 0.72f, 0.18f)
                : new Color(0.2f, 0.24f, 0.3f);
        }



        internal bool TryApplyPurchasedItemEffect(ItemData itemData, out string message)
        {
            message = string.Empty;

            if (itemData == null || Context == null)
            {
                message = "유효하지 않은 베팅 아이템입니다.";
                return false;
            }

            if (IsPhaseCompleted || (m_DraftTicket != null && m_DraftTicket.IsPlaced))
            {
                message = "이미 배팅이 확정되었습니다.";
                return false;
            }

            if (itemData.ItemType == ItemType.AdditionalBetTicket)
            {
                message = $"추가 배팅권을 사용했습니다. (+{AdditionalBetBonusCall} Col)";
                RefreshWagerPreview();
                OnItemUsed?.Invoke(itemData);
                return true;
            }

            if (itemData.ItemType == ItemType.Insurance)
            {
                message = "보험을 사용했습니다. 패배 시 배팅 Col을 돌려받습니다.";
                RefreshWagerPreview();
                OnItemUsed?.Invoke(itemData);
                return true;
            }

            if (itemData.ItemType != ItemType.RerollTicket)
            {
                message = "베팅 아이템이 아닙니다.";
                return false;
            }

            if (!CanRerollSpecialBets)
            {
                message = m_DraftTicket?.Faction == FactionPrediction.Draw
                    ? "무승부는 서브 베팅과 리롤을 사용할 수 없습니다."
                    : "팀 메인 베팅과 사용 가능한 서브 베팅이 필요합니다.";
                return false;
            }

            if (!Context.RerollSpecialBets())
            {
                message = "현재 라운드에는 리롤할 특수 베팅이 없습니다.";
                return false;
            }

            m_DraftTicket?.ClearSpecialPredictions();
            RefreshSpecialBetAvailability();
            UpdateSurvivingSlotAvailability();
            RefreshBetSummary();

            message = $"특수 배팅이 {string.Join(", ", Context.ActiveSpecialBets)}로 변경되었습니다.";
            OnItemUsed?.Invoke(itemData);
            return true;
        }

        internal void RestorePurchasedItemState(
            IReadOnlyList<SpecialBetType> previousSpecialBetOrder,
            BettingDraftSpecialPredictionState previousDraftSpecialPredictions = null)
        {
            Context?.RestoreSpecialBetOrder(previousSpecialBetOrder);
            previousDraftSpecialPredictions?.Restore(m_DraftTicket);
            RefreshSpecialBetAvailability();
            UpdateSurvivingSlotAvailability();
            if (m_DraftTicket != null)
            {
                RefreshBetSummary();
            }
        }

        internal BettingDraftSpecialPredictionState GetDraftSpecialPredictionsForItemUse()
        {
            return m_DraftTicket == null ? null : new BettingDraftSpecialPredictionState(m_DraftTicket);
        }

        internal IReadOnlyList<SpecialBetType> GetSpecialBetOrderForItemUse()
        {
            return Context?.SpecialBetOrder;
        }

        public void AnimateNowCol(int targetCall)
        {
            if (m_NowColInfoText == null) return;
            int from = Context != null ? Mathf.Max(0, Context.CurrentCall - (Context.Settlement?.PayoutCall ?? 0)) : 0;
            AnimateNowCol(from, targetCall);
        }

        public void AnimateNowCol(int fromCall, int targetCall)
        {
            if (m_NowColInfoText == null) return;
            DOTween.To(() => fromCall, SetNowCol, Mathf.Max(0, targetCall), 0.45f).SetEase(Ease.OutCubic).SetTarget(m_NowColInfoText);
        }

        public void PlayNowColRewardAnimation(RectTransform source, int fromCall, int targetCall)
        {
            int reward = Mathf.Max(0, targetCall - fromCall);
            ResolveNowColImage();
            if (source == null || m_NowColImage == null || m_NowColImage.sprite == null || reward <= 0)
            {
                AnimateNowCol(fromCall, targetCall);
                return;
            }

            int received = 0;
            int displayed = fromCall;
            SetNowCol(fromCall);
            UI_FlyingRewardEffect.Play(source, m_NowColImage.rectTransform, m_NowColImage.sprite, reward, amount =>
            {
                received += amount;
                int nextValue = fromCall + received;
                m_NowColInfoText.DOKill();
                DOTween.To(() => displayed, value =>
                {
                    displayed = value;
                    SetNowCol(value);
                }, nextValue, 0.18f).SetEase(Ease.OutCubic).SetTarget(m_NowColInfoText).SetUpdate(true);
            }, () =>
            {
                m_NowColInfoText.DOKill();
                SetNowCol(targetCall);
            }, previewText: $"+{reward} Col");
        }

        private void EnsureSharedTopBar()
        {
            if (m_BettingUi != null)
            {
                m_BettingUi.BindAndShow(this, Context, StageManager.Instance?.PlayerState);
            }
        }

        private void ResolveNowColImage()
        {
            if (m_NowColImage != null) return;
            Transform root = m_BettingUi != null ? m_BettingUi.transform : transform;
            Transform icon = FindDescendant(root, "NowCol_Image");
            if (icon != null) m_NowColImage = icon.GetComponent<Image>();
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            if (root == null) return null;
            if (root.name == objectName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendant(root.GetChild(i), objectName);
                if (found != null) return found;
            }
            return null;
        }

        private void SetBettingContentVisible(bool visible)
        {
            if (m_BettingContentCanvasGroup == null) return;
            m_BettingContentCanvasGroup.gameObject.SetActive(true);
            m_BettingContentCanvasGroup.alpha = visible ? 1f : 0f;
            m_BettingContentCanvasGroup.interactable = visible;
            m_BettingContentCanvasGroup.blocksRaycasts = visible;
        }

        private async Awaitable RevealBettingContentFromBottomAsync(CancellationToken token)
        {
            if (UsesContinuousPresentation)
            {
                SetBettingContentVisible(true);
                LockInteractionForCombatPreparation();
                await RevealContinuousPanelAsync(token);
                return;
            }
            if (m_BettingContentCanvasGroup == null) return;

            RectTransform contentRect = m_BettingContentCanvasGroup.transform as RectTransform;
            if (contentRect == null) return;

            CacheBettingContentRestingPosition();
            RectTransform parentRect = contentRect.parent as RectTransform;
            float slideDistance = parentRect != null
                ? Mathf.Max(parentRect.rect.height, contentRect.rect.height)
                : Screen.height;

            contentRect.DOKill();
            contentRect.anchoredPosition = m_BettingContentRestingPosition + Vector2.down * slideDistance;
            m_BettingContentCanvasGroup.gameObject.SetActive(true);
            m_BettingContentCanvasGroup.alpha = 1f;
            m_BettingContentCanvasGroup.interactable = false;
            m_BettingContentCanvasGroup.blocksRaycasts = false;

            Tween slideTween = contentRect
                .DOAnchorPos(m_BettingContentRestingPosition, 0.5f)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
            await AwaitTweenAsync(slideTween, token);
            token.ThrowIfCancellationRequested();
        }

        private void CacheBettingContentRestingPosition()
        {
            if (m_HasBettingContentRestingPosition || m_BettingContentCanvasGroup == null) return;
            if (m_BettingContentCanvasGroup.transform is not RectTransform contentRect) return;
            m_BettingContentRestingPosition = contentRect.anchoredPosition;
            m_HasBettingContentRestingPosition = true;
        }

        private void ResetBettingContentPosition()
        {
            CacheBettingContentRestingPosition();
            if (!m_HasBettingContentRestingPosition || m_BettingContentCanvasGroup == null) return;
            if (m_BettingContentCanvasGroup.transform is RectTransform contentRect)
            {
                contentRect.DOKill();
                contentRect.anchoredPosition = m_BettingContentRestingPosition;
            }
        }

        private void SetNowCol(int value)
        {
            if (m_NowColInfoText != null) m_NowColInfoText.text = FormatCol(value);
        }

        /// <summary>판돈을 조절하는 곳을 첫 입력 전까지 살짝 키웠다 줄여 눈에 띄게 합니다.</summary>
        private void StartSliderAttention()
        {
            m_SliderTouched = false;
            Transform target = GetWagerAttentionTarget();
            if (target == null) return;
            target.DOKill();
            target.localScale = Vector3.one;
            m_SliderAttentionTween = target.DOScale(1.12f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        private void StopSliderAttention()
        {
            if (m_SliderTouched) return;
            m_SliderTouched = true;
            Transform target = GetWagerAttentionTarget();
            if (target != null)
            {
                target.DOKill();
                target.localScale = Vector3.one;
            }
        }

        /// <summary>지폐 입력이 있으면 지갑의 지폐를, 없으면 슬라이더 손잡이를 강조합니다.</summary>
        private Transform GetWagerAttentionTarget()
        {
            if (m_BillWager != null && m_BillWager.AttentionTarget != null) return m_BillWager.AttentionTarget;
            return m_WagerSlider != null ? m_WagerSlider.handleRect : null;
        }

        /// <summary>확정 도장이 찍히는 짧은 연출입니다. 살짝 떠 있다가 눌러 찍히듯 제자리로 돌아옵니다.</summary>
        private void PlayConfirmStamp()
        {
            if (m_ConfirmBetButton == null) return;
            Transform stamp = m_ConfirmBetButton.transform;
            stamp.DOKill();
            stamp.localScale = Vector3.one * 1.22f;
            stamp.DOScale(1f, 0.16f).SetEase(Ease.InCubic).SetUpdate(true);
        }

        private void RefreshConfirmAttention(bool valid)
        {
            if (!valid || m_ConfirmBetButton == null)
            {
                m_ConfirmAttentionTween?.Kill();
                RestoreConfirmAttentionGraphic();
                return;
            }
            if (m_ConfirmAttentionTween != null && m_ConfirmAttentionTween.IsActive()) return;
            m_ConfirmAttentionGraphic = m_ConfirmBetButton.targetGraphic;
            if (m_ConfirmAttentionGraphic == null) return;
            if (!m_HasConfirmAttentionGraphicColor)
            {
                m_ConfirmAttentionGraphicColor = m_ConfirmAttentionGraphic.color;
                m_HasConfirmAttentionGraphicColor = true;
            }
            m_ConfirmAttentionGraphic.DOKill();
            m_ConfirmAttentionGraphic.color = m_ConfirmAttentionGraphicColor;
            m_ConfirmAttentionTween = m_ConfirmAttentionGraphic
                .DOFade(0.55f, 0.55f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void StopAttention()
        {
            StopSliderAttention();
            SetTeamPickAttention(false);
            m_ConfirmAttentionTween?.Kill();
            RestoreConfirmAttentionGraphic();
        }

        private void NotifyPracticeWagerAdjusted()
        {
            if (m_PracticeGuide != null && m_PracticeGuide.NotifyWagerAdjusted()) RefreshPracticeGuide();
        }

        /// <summary>연습판 안내 띠에 현재 단계의 한 줄을 그리고, 그 단계에서 누를 곳을 강조합니다.</summary>
        private void RefreshPracticeGuide()
        {
            if (m_PracticeGuideView == null && m_BettingUi != null)
            {
                m_PracticeGuideView = m_BettingUi.PracticeGuide;
            }

            PracticeGuideStep step = CurrentPracticeGuideStep;
            if (m_PracticeGuideView != null)
            {
                if (step == PracticeGuideStep.None)
                {
                    m_PracticeGuideView.Hide();
                }
                else
                {
                    m_PracticeGuideView.Show(
                        PracticeBettingGuide.BuildText(
                            step,
                            FormationSummary.Create(Context.TeamADeployments, Team.Red),
                            FormationSummary.Create(Context.TeamBDeployments, Team.Blue),
                            m_DraftTicket != null ? m_DraftTicket.Multiplier : 0),
                        PracticeBettingGuide.UsesLowerSlot(step));
                }
            }

            RefreshPracticeAttention(step);
        }

        /// <summary>안내 단계에 맞춰 팀 선택 칸이나 지갑을 강조합니다. 화면이 열려 입력을 받는 동안만 움직입니다.</summary>
        private void RefreshPracticeAttention(PracticeGuideStep step)
        {
            if (!m_PracticeGuideRunning || !Application.isPlaying) return;

            SetTeamPickAttention(step == PracticeGuideStep.PickTeam);

            bool walletActive = m_SliderAttentionTween != null && m_SliderAttentionTween.IsActive();
            if (step == PracticeGuideStep.AdjustWager)
            {
                if (!walletActive) StartSliderAttention();
            }
            else if (walletActive)
            {
                StopSliderAttention();
            }
        }

        /// <summary>팀을 고를 차례일 때 메인 베팅 선택 칸의 색을 밝혔다 되돌립니다.</summary>
        private void SetTeamPickAttention(bool active)
        {
            bool running = m_TeamPickAttentionTween != null && m_TeamPickAttentionTween.IsActive();
            if (active == running) return;

            if (running)
            {
                m_TeamPickAttentionTween.Kill();
                if (m_TeamPickAttentionGraphic != null) m_TeamPickAttentionGraphic.color = m_TeamPickAttentionGraphicColor;
            }

            m_TeamPickAttentionTween = null;
            if (!active || m_WinningTeamDropdown == null || m_WinningTeamDropdown.targetGraphic == null) return;

            m_TeamPickAttentionGraphic = m_WinningTeamDropdown.targetGraphic;
            m_TeamPickAttentionGraphicColor = m_TeamPickAttentionGraphic.color;
            m_TeamPickAttentionTween = m_TeamPickAttentionGraphic
                .DOColor(TeamPickAttentionColor, 0.5f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void Update()
        {
            if (!m_PracticeGuideRunning || m_PracticeGuide == null) return;
            if (m_PracticeGuide.Tick(Time.unscaledDeltaTime)) RefreshPracticeGuide();
        }

        private void RestoreConfirmAttentionGraphic()
        {
            if (m_ConfirmAttentionGraphic == null || !m_HasConfirmAttentionGraphicColor) return;
            m_ConfirmAttentionGraphic.DOKill();
            m_ConfirmAttentionGraphic.color = m_ConfirmAttentionGraphicColor;
        }

        /// <summary>메인 필수 티켓을 확정하여 원금을 차감하고 퀘스트 배팅 이벤트를 기록합니다.</summary>
        private void OnConfirmBetClicked()
        {
            // 확정은 한 번만 받습니다. 반복 입력은 원금을 다시 차감하지 않습니다.
            if (!CanEditWager)
            {
                return;
            }

            m_DraftTicket.SetItemUsages(
                Context.RoundItemUsage.HasUsed(ItemType.AdditionalBetTicket),
                Context.RoundItemUsage.HasUsed(ItemType.Insurance));
            int callBeforeBet = Context.CurrentCall;
            if (!Context.StageSession.TryPlaceBet(m_DraftTicket, Context, out string error))
            {
                SoundManager.Instance?.PlaySfx(SfxIds.ButtonNegative);
                Debug.LogError($"[BettingPhase] {error}");
                return;
            }

            Context.BetTicket = m_DraftTicket;
            // 연습 Col 배팅은 퀘스트 집계에 남기지 않습니다.
            if (!Context.IsPractice)
            {
                EventManager.Instance?.RecordBetPlaced(m_DraftTicket, Context.CurrentRound);
            }
            SoundManager.Instance?.PlaySfx(SfxIds.ButtonPositive);
            StopAttention();
            if (m_PracticeGuide != null)
            {
                m_PracticeGuide.NotifyConfirmed();
                RefreshPracticeGuide();
            }
            PlayConfirmStamp();
            AnimateNowCol(callBeforeBet, Context.CurrentCall);
            CompletePhase();
            // 확정한 뒤에는 지폐와 도장을 잠가 금액을 더 고칠 수 없음을 보여줍니다.
            if (m_ConfirmBetButton != null) m_ConfirmBetButton.interactable = false;
            RefreshBillWagerView();
            if (UsesContinuousPresentation) LockInteractionForCombatPreparation();
            m_PhaseCompletionSource?.TrySetResult();
        }

#pragma warning disable CS1998 // Phase API requires an Awaitable even though this transition is now immediate.
        public override async Awaitable ExitPhaseAsync(CancellationToken token)
        {
            UnsubscribeEvents();
            StopAttention();
            m_PracticeGuideRunning = false;
            if (m_PracticeGuideView != null) m_PracticeGuideView.Hide();
            CanvasGroup canvasGroup = m_BettingContentCanvasGroup ?? m_BettingCanvasGroup;
            if (canvasGroup != null && canvasGroup.gameObject != null)
            {
                canvasGroup.DOKill();
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.gameObject.SetActive(false);
            }
            ResetBettingContentPosition();
            if (this != null && transform != null)
                transform.DOKill();
        }
#pragma warning restore CS1998

        private static async Awaitable AwaitTweenAsync(Tween tween, CancellationToken token)
        {
            if (tween == null || !tween.IsActive()) return;
            using (token.Register(() =>
            {
                if (tween != null && tween.IsActive()) tween.Kill();
            }))
            {
                try
                {
                    await tween.AsyncWaitForCompletion();
                }
                catch (MissingReferenceException)
                {
                    // The UI can be destroyed while the phase is being cancelled or the scene is unloading.
                }
            }
        }

        private void OnDestroy()
        {
            transform.DOKill();
            UnsubscribeEvents();
        }
    }
}
#endif
