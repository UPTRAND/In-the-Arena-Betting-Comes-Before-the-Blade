#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using DG.Tweening;
using InTheArena.MainGame;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.UI
{
    [DisallowMultipleComponent]
    public sealed class UI_ResultPhase : UI_Base
    {
        [Header("Result Summary")]
        [SerializeField] private RectTransform m_MyBet;
        [SerializeField] private TMP_Text m_BetText;
        [SerializeField] private RectTransform m_MyOdds;
        [SerializeField] private TMP_Text m_OddsText;
        [SerializeField] private RectTransform m_MyResult;
        [SerializeField] private TMP_Text m_ResultText;
        [SerializeField] private Button m_ContinueButton;

        [Header("Betting Result List")]
        [SerializeField] private RectTransform m_BettingsGroup;
        [SerializeField] private GameObject m_BettingBoxTemplate;

        [Header("Match Outcome / Footer (비어 있으면 런타임에 기존 스타일로 생성)")]
        [SerializeField] private TMP_Text m_OutcomeText;
        [SerializeField] private TMP_Text m_BalanceText;
        [SerializeField] private TMP_Text m_FooterInfoText;
        private GameObject m_TitleOrnament;
        [SerializeField] private TMP_Text m_ContinueLabel;
        [SerializeField] private Button m_SecondaryButton;
        [SerializeField] private TMP_Text m_SecondaryLabel;

        private readonly List<BetEntry> m_Entries = new List<BetEntry>(4);
        private readonly List<BettingBoxView> m_BettingBoxes = new List<BettingBoxView>(4);

        private RoundBetTicket m_Ticket;
        private CombatResultSnapshot m_CombatResult;
        private BetSettlement m_Settlement;
        private Sequence m_ResultSequence;
        private Sequence m_FinalResultSequence;
        private Vector2 m_MyBetStartPosition;
        private Vector2 m_MyOddsStartPosition;
        private bool m_HasSummaryStartPositions;
        private bool m_ResultSfxPlayed;
        private string m_UnitLabel = "Col";
        private int m_CallAfterSettlement = -1;
        private string m_DefaultContinueLabel;
        private Vector2 m_ContinueButtonPosition;
        private Vector2 m_ContinueButtonSize;
        private bool m_HasContinueButtonLayout;

        /// <summary>최종 지급액이 화면에 공개된 뒤에만 발생합니다.</summary>
        public event Action ContinueClicked;
        public event Action SecondaryClicked;
        public event Action PayoutRevealCompleted;

        public RectTransform MyResultTransform => m_MyResult;

        /// <summary>이번 정산의 최종 지급액이 공개되었는지 여부입니다.</summary>
        public bool IsPayoutRevealed { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            ResolveReferences();
            CacheSummaryStartPositions();
            if (m_ContinueButton != null)
                m_ContinueButton.onClick.AddListener(OnContinueButtonClicked);
        }

        /// <summary>
        /// 이번 라운드의 확정 티켓·전투 결과·정산을 연결합니다.
        /// <paramref name="callAfterSettlement"/>는 정산을 반영한 잔액이며 0 미만이면 표시하지 않습니다.
        /// </summary>
        public void Configure(
            RoundBetTicket ticket,
            CombatResultSnapshot combatResult,
            BetSettlement settlement,
            string unitLabel = "Col",
            int callAfterSettlement = -1)
        {
            CancelResultAnimation();
            m_Ticket = ticket;
            m_CombatResult = combatResult;
            m_Settlement = settlement;
            m_UnitLabel = string.IsNullOrEmpty(unitLabel) ? "Col" : unitLabel;
            m_CallAfterSettlement = callAfterSettlement;
            m_ResultSfxPlayed = false;
            IsPayoutRevealed = false;
            if (m_ContinueButton != null)
                m_ContinueButton.interactable = true;
            ResolveReferences();
            SetFooter(null);
        }

        public void Refresh()
        {
            ResolveReferences();
            CacheSummaryStartPositions();
            CancelResultAnimation();
            BuildEntries();
            BuildBettingBoxes();
            ResetSummaryDisplay();
        }

        /// <summary>항목별 판정을 순서대로 표시하고 무승부 3배 또는 팀 배당을 연출합니다.</summary>
        public void PlayResultAnimation()
        {
            // 화면이 들어오는 동안 이미 최종 금액을 공개했다면 연출을 다시 시작하지 않습니다.
            if (IsPayoutRevealed) return;

            CancelResultAnimation();
            if (m_Entries.Count == 0)
            {
                ShowFinalResult();
                return;
            }

            bool oddsStopped = false;
            m_ResultSequence = DOTween.Sequence().SetTarget(this).SetUpdate(true);
            for (int i = 0; i < m_BettingBoxes.Count; i++)
            {
                BettingBoxView box = m_BettingBoxes[i];
                BetEntry entry = m_Entries[i];
                bool updateOdds = !oddsStopped;
                int displayedOdds = 0;
                if (updateOdds)
                {
                    if (entry.IsCorrect)
                    {
                        if (m_Ticket.Faction == FactionPrediction.Draw)
                        {
                            displayedOdds = 3;
                        }
                        else
                        {
                            displayedOdds = 1 << (i + 1);
                        }
                    }
                    else
                    {
                        oddsStopped = true;
                    }
                }

                m_ResultSequence.AppendInterval(i == 0 ? 0.08f : 0.12f);
                m_ResultSequence.AppendCallback(() =>
                {
                    box.Reveal();
                    if (updateOdds) UpdateOdds(displayedOdds);
                });
                m_ResultSequence.Append(box.PlayRevealTween());
                if (updateOdds && m_MyOdds != null)
                    m_ResultSequence.Append(m_MyOdds.DOPunchScale(Vector3.one * 0.12f, 0.16f, 4, 0.65f));
            }

            m_ResultSequence.AppendInterval(0.35f);
            m_ResultSequence.Append(BuildSummaryExitTween());
            m_ResultSequence.AppendInterval(0.08f);
            m_ResultSequence.AppendCallback(() => ShowFinalResult());
        }

        /// <summary>
        /// 진행 중인 연출을 건너뛰고 항목별 판정과 최종 지급액을 즉시 표시합니다.
        /// 정산 도중 계속을 눌러도 최종 금액을 먼저 보여 주기 위한 경로입니다.
        /// </summary>
        public void RevealFinalResultImmediately()
        {
            if (IsPayoutRevealed) return;

            CancelResultAnimation();
            bool allCorrect = m_Entries.Count > 0;
            for (int i = 0; i < m_BettingBoxes.Count; i++)
            {
                m_BettingBoxes[i].RevealImmediately();
                if (i < m_Entries.Count && !m_Entries[i].IsCorrect) allCorrect = false;
            }

            if (m_Entries.Count > 0)
            {
                int odds = !allCorrect
                    ? 0
                    : m_Ticket != null && m_Ticket.Faction == FactionPrediction.Draw ? 3 : 1 << m_Entries.Count;
                UpdateOdds(odds);
            }

            HideSummaryImmediately(m_MyBet);
            HideSummaryImmediately(m_MyOdds);
            ShowFinalResult(true);
        }

        /// <summary>
        /// 결과 화면 하단의 주 버튼 문구, 보조 버튼, 안내 한 줄을 설정합니다.
        /// 주 버튼 문구가 비어 있으면 기본 문구로 되돌리고, 보조 버튼 문구가 비어 있으면 숨깁니다.
        /// </summary>
        public void SetFooter(string primaryLabel, string secondaryLabel = null, string info = null)
        {
            bool needsExtras = !string.IsNullOrEmpty(secondaryLabel) || !string.IsNullOrEmpty(info);
            if (needsExtras) EnsureFooterElements();

            if (m_ContinueLabel != null)
            {
                m_ContinueLabel.text = string.IsNullOrEmpty(primaryLabel) ? m_DefaultContinueLabel : primaryLabel;
            }

            bool hasSecondary = !string.IsNullOrEmpty(secondaryLabel) && m_SecondaryButton != null;
            if (m_SecondaryButton != null)
            {
                m_SecondaryButton.gameObject.SetActive(hasSecondary);
                m_SecondaryButton.interactable = hasSecondary;
                if (hasSecondary && m_SecondaryLabel != null) m_SecondaryLabel.text = secondaryLabel;
            }
            LayoutFooterButtons(hasSecondary);

            if (m_FooterInfoText != null)
            {
                bool hasInfo = !string.IsNullOrEmpty(info);
                m_FooterInfoText.gameObject.SetActive(hasInfo);
                m_FooterInfoText.text = hasInfo ? info : string.Empty;
            }
        }

        /// <summary>주 버튼 입력 가능 여부를 바꿉니다. 선택지가 하나만 남았을 때 사용합니다.</summary>
        public void SetPrimaryInteractable(bool interactable)
        {
            if (m_ContinueButton != null) m_ContinueButton.interactable = interactable;
        }

        public void CancelResultAnimation()
        {
            KillSequence(ref m_ResultSequence);
            KillSequence(ref m_FinalResultSequence);
            foreach (BettingBoxView box in m_BettingBoxes)
                box.KillTween();
            m_MyBet?.DOKill();
            m_MyOdds?.DOKill();
            m_MyResult?.DOKill();
            m_ResultText?.DOKill();
        }

        /// <summary>확정 티켓의 메인과 팀 기준 서브를 항목별 적중 결과로 구성합니다.</summary>
        private void BuildEntries()
        {
            m_Entries.Clear();
            if (m_Ticket == null || m_Settlement == null)
            {
                return;
            }

            if (m_Ticket.Faction != FactionPrediction.NotSelected)
            {
                m_Entries.Add(new BetEntry(
                    $"필수 메인 베팅 · {FormatFaction(m_Ticket.Faction)}",
                    IsMatched(BetCategory.Faction)));
            }

            if (m_Ticket.RemainingTime.HasValue)
            {
                m_Entries.Add(new BetEntry(
                    $"\uC885\uB8CC \uC2DC\uAC04 \u00B7 {FormatRemainingTime(m_Ticket.RemainingTime.Value)}",
                    IsMatched(BetCategory.RemainingTime)));
            }

            if (m_Ticket.OddEven.HasValue)
            {
                m_Entries.Add(new BetEntry(
                    $"{FormatFaction(m_Ticket.Faction)} 생존 수 홀짝 · {FormatOddEven(m_Ticket.OddEven.Value)}",
                    IsMatched(BetCategory.OddEven)));
            }

            if (m_Ticket.FirstEliminatedColumn.HasValue)
            {
                m_Entries.Add(new BetEntry(
                    $"\uCCAB \uC804\uBA78 \uC5F4 \u00B7 {FormatFirstEliminatedColumn(m_Ticket.FirstEliminatedColumn.Value)}",
                    IsMatched(BetCategory.FirstEliminatedColumn)));
            }

            if (m_Ticket.SurvivingRow.HasValue)
            {
                m_Entries.Add(new BetEntry(
                    $"생존 행 · {FormatSurvivingRow(m_Ticket.SurvivingRow.Value)}",
                    IsMatched(BetCategory.SurvivingRow)));
            }

            if (m_Entries.Count > 4)
            {
                m_Entries.RemoveRange(4, m_Entries.Count - 4);
            }
        }

        /// <summary>
        /// 정산 계층이 확정한 항목별 적중 결과를 UI 표시에도 그대로 사용합니다.
        /// </summary>
        private bool IsMatched(BetCategory category)
        {
            for (int i = 0; i < m_Settlement.Outcomes.Count; i++)
            {
                BetOutcome outcome = m_Settlement.Outcomes[i];
                if (outcome.Category == category)
                {
                    return outcome.IsSelected && outcome.IsMatched;
                }
            }

            return false;
        }

        private void BuildBettingBoxes()
        {
            ClearBettingBoxes();
            if (m_BettingsGroup == null || m_BettingBoxTemplate == null) return;

            m_BettingBoxTemplate.SetActive(false);
            foreach (BetEntry entry in m_Entries)
            {
                GameObject boxObject = Instantiate(m_BettingBoxTemplate, m_BettingsGroup);
                boxObject.name = "Betting_Box_Result";
                var box = new BettingBoxView(boxObject, entry);
                box.Initialize();
                m_BettingBoxes.Add(box);
            }
        }

        private void ClearBettingBoxes()
        {
            foreach (BettingBoxView box in m_BettingBoxes)
            {
                box.KillTween();
                if (box.Root != null) Destroy(box.Root);
            }
            m_BettingBoxes.Clear();
        }

        private void ResetSummaryDisplay()
        {
            if (m_BetText != null) m_BetText.text = $"{m_Ticket?.WagerCall ?? 0} {m_UnitLabel}";
            UpdateOdds(0);
            if (m_ResultText != null) m_ResultText.text = $"0 {m_UnitLabel}";
            RefreshOutcomeText();
            if (m_BalanceText != null) m_BalanceText.gameObject.SetActive(false);

            ResetSummaryTransform(m_MyBet, m_MyBetStartPosition);
            ResetSummaryTransform(m_MyOdds, m_MyOddsStartPosition);
            if (m_MyResult != null)
            {
                m_MyResult.gameObject.SetActive(false);
                m_MyResult.localScale = Vector3.one;
                GetCanvasGroup(m_MyResult).alpha = 1f;
            }
        }

        private void UpdateOdds(int multiplier)
        {
            if (m_OddsText != null) m_OddsText.text = $"\u00D7{multiplier}";
        }

        private Tween BuildSummaryExitTween()
        {
            if (m_MyBet == null || m_MyOdds == null) return DOTween.Sequence();
            Sequence sequence = DOTween.Sequence();
            sequence.Join(m_MyBet.DOAnchorPos(Vector2.zero, 0.28f).SetEase(Ease.InOutQuad));
            sequence.Join(m_MyOdds.DOAnchorPos(Vector2.zero, 0.28f).SetEase(Ease.InOutQuad));
            sequence.Join(m_MyBet.DOScale(0.82f, 0.28f).SetEase(Ease.InBack));
            sequence.Join(m_MyOdds.DOScale(0.82f, 0.28f).SetEase(Ease.InBack));
            sequence.Join(GetCanvasGroup(m_MyBet).DOFade(0f, 0.22f));
            sequence.Join(GetCanvasGroup(m_MyOdds).DOFade(0f, 0.22f));
            return sequence;
        }

        private void ShowFinalResult(bool immediate = false)
        {
            if (m_MyResult == null)
            {
                NotifyPayoutRevealed();
                return;
            }

            if (!m_ResultSfxPlayed && m_Settlement != null)
            {
                m_ResultSfxPlayed = true;
                SoundManager.Instance?.PlaySfx(
                    m_Settlement.IsWin ? SfxIds.BettingWin : SfxIds.BettingFail);
            }

            int payout = Mathf.Max(0, m_Settlement?.PayoutCall ?? 0);
            m_MyResult.gameObject.SetActive(true);
            CanvasGroup group = GetCanvasGroup(m_MyResult);
            KillSequence(ref m_FinalResultSequence);

            if (immediate)
            {
                m_MyResult.localScale = Vector3.one;
                group.alpha = 1f;
                if (m_ResultText != null) m_ResultText.text = $"{payout} {m_UnitLabel}";
                NotifyPayoutRevealed();
                return;
            }

            m_MyResult.localScale = Vector3.one * 0.82f;
            group.alpha = 0f;
            m_FinalResultSequence = DOTween.Sequence().SetTarget(m_MyResult).SetUpdate(true);
            m_FinalResultSequence.Join(group.DOFade(1f, 0.2f));
            m_FinalResultSequence.Join(m_MyResult.DOScale(1f, 0.32f).SetEase(Ease.OutBack));
            m_FinalResultSequence.Join(DOTween.To(() => 0, value =>
            {
                if (m_ResultText != null) m_ResultText.text = $"{value} {m_UnitLabel}";
            }, payout, payout > 0 ? 0.65f : 0.15f).SetEase(Ease.OutCubic));
            m_FinalResultSequence.OnComplete(NotifyPayoutRevealed);
        }

        /// <summary>최종 지급액 공개를 한 번만 알리고 정산 후 잔액을 함께 표시합니다.</summary>
        private void NotifyPayoutRevealed()
        {
            if (IsPayoutRevealed) return;
            IsPayoutRevealed = true;
            ShowBalanceText();
            PayoutRevealCompleted?.Invoke();
        }

        /// <summary>기록된 전투 결과의 승패와 팀별 생존 수를 한 줄로 표시합니다.</summary>
        private void RefreshOutcomeText()
        {
            if (m_CombatResult == null)
            {
                if (m_OutcomeText != null) m_OutcomeText.gameObject.SetActive(false);
                SetTitleOrnamentVisible(true);
                return;
            }

            EnsureOutcomeElements();
            if (m_OutcomeText == null) return;
            m_OutcomeText.gameObject.SetActive(true);
            m_OutcomeText.text = FormatOutcome(m_CombatResult);
            SetTitleOrnamentVisible(false);
        }

        /// <summary>
        /// 제목 아래 장식의 표시 여부를 바꿉니다. 결과 한 줄이 그 자리를 쓰므로 함께 보이면 겹칩니다.
        /// </summary>
        private void SetTitleOrnamentVisible(bool visible)
        {
            if (m_TitleOrnament == null)
            {
                Transform ornament = FindDescendant(transform, "Deko_Up");
                if (ornament == null) return;
                m_TitleOrnament = ornament.gameObject;
            }

            m_TitleOrnament.SetActive(visible);
        }

        private void ShowBalanceText()
        {
            if (m_CallAfterSettlement < 0 || m_Settlement == null) return;
            EnsureOutcomeElements();
            if (m_BalanceText == null) return;
            m_BalanceText.gameObject.SetActive(true);
            m_BalanceText.text = FormatBalance(m_Settlement, m_CallAfterSettlement, m_UnitLabel);
        }

        /// <summary>전투 결과 스냅샷의 승자와 생존 수를 그대로 문장으로 만듭니다.</summary>
        public static string FormatOutcome(CombatResultSnapshot result)
        {
            if (result == null) return string.Empty;
            string winner = result.Winner switch
            {
                Team.Red => "레드 승리",
                Team.Blue => "블루 승리",
                _ => "무승부"
            };
            return $"{winner} · 생존 레드 {result.RedAliveCount} / 블루 {result.BlueAliveCount}";
        }

        /// <summary>정산 결과의 지급액과 정산 후 잔액을 한 줄로 만듭니다.</summary>
        public static string FormatBalance(BetSettlement settlement, int callAfterSettlement, string unitLabel)
        {
            if (settlement == null) return string.Empty;
            string unit = string.IsNullOrEmpty(unitLabel) ? "Col" : unitLabel;
            return $"지급 {Mathf.Max(0, settlement.PayoutCall)} · 정산 후 {Mathf.Max(0, callAfterSettlement)} {unit}";
        }

        private static void HideSummaryImmediately(RectTransform target)
        {
            if (target == null) return;
            target.DOKill();
            GetCanvasGroup(target).alpha = 0f;
        }

        /// <summary>프리팹에 연결되지 않은 결과 문구를 제목 글꼴로 만들어 빈 영역에 배치합니다.</summary>
        private void EnsureOutcomeElements()
        {
            if (m_OutcomeText != null && m_BalanceText != null) return;
            RectTransform panel = ContinuousPhasePresentation.GetResultPanel(transform);
            TMP_Text template = FindDescendant(transform, "ResultText")?.GetComponent<TMP_Text>();
            if (panel == null || template == null) return;

            // 에디터의 미연결 직렬화 참조는 ??=로 판별할 수 없으므로 Unity null 비교를 사용합니다.
            if (m_OutcomeText == null)
            {
                // 제목 글자(아래 끝 약 -150)와 배팅 내역 목록(위 끝 -215) 사이, 제목 장식이 있던 띠에 놓습니다.
                m_OutcomeText = CreatePanelText(template, panel, "Outcome_Text", new Vector2(0.5f, 1f), new Vector2(0f, -194f), new Vector2(620f, 46f), 32f);
            }
            if (m_BalanceText == null)
            {
                m_BalanceText = CreatePanelText(template, panel, "Balance_Text", new Vector2(0.5f, 0f), new Vector2(0f, 441f), new Vector2(620f, 56f), 32f);
            }
        }

        /// <summary>보조 버튼과 안내 문구를 기존 계속 버튼·제목 스타일을 복제하여 준비합니다.</summary>
        private void EnsureFooterElements()
        {
            if (m_ContinueButton == null) return;
            RectTransform panel = ContinuousPhasePresentation.GetResultPanel(transform);
            TMP_Text template = FindDescendant(transform, "ResultText")?.GetComponent<TMP_Text>();

            if (m_FooterInfoText == null && panel != null && template != null)
            {
                // 계속 버튼 위 끝(210)과 지급액 상자 아래 끝(약 310) 사이에 놓아 버튼 글자와 겹치지 않게 합니다.
                m_FooterInfoText = CreatePanelText(template, panel, "FooterInfo_Text", new Vector2(0.5f, 0f), new Vector2(0f, 258f), new Vector2(650f, 44f), 26f);
            }

            if (m_SecondaryButton == null)
            {
                GameObject clone = Instantiate(m_ContinueButton.gameObject, m_ContinueButton.transform.parent);
                clone.name = "SecondaryButton";
                m_SecondaryButton = clone.GetComponent<Button>();
                m_SecondaryLabel = clone.GetComponentInChildren<TMP_Text>(true);
                if (m_SecondaryLabel != null) EnableLabelAutoSize(m_SecondaryLabel);
                clone.SetActive(false);
            }

            if (m_SecondaryButton != null)
            {
                m_SecondaryButton.onClick.RemoveListener(OnSecondaryButtonClicked);
                m_SecondaryButton.onClick.AddListener(OnSecondaryButtonClicked);
            }
        }

        private static TMP_Text CreatePanelText(
            TMP_Text template, RectTransform parent, string objectName,
            Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            TMP_Text text = Instantiate(template, parent);
            text.name = objectName;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMax = fontSize;
            text.fontSizeMin = Mathf.Min(16f, fontSize);
            text.fontSize = fontSize;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }

        private static void EnableLabelAutoSize(TMP_Text label)
        {
            float authored = label.fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMax = authored;
            label.fontSizeMin = Mathf.Min(22f, authored);
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>보조 버튼이 있으면 두 버튼을 좌우로 나누고, 없으면 계속 버튼을 원래 자리로 되돌립니다.</summary>
        private void LayoutFooterButtons(bool hasSecondary)
        {
            if (m_ContinueButton == null || !m_HasContinueButtonLayout) return;
            RectTransform primary = m_ContinueButton.transform as RectTransform;
            if (primary == null) return;

            if (!hasSecondary)
            {
                primary.anchoredPosition = m_ContinueButtonPosition;
                primary.sizeDelta = m_ContinueButtonSize;
                return;
            }

            const float gap = 16f;
            float width = Mathf.Min(m_ContinueButtonSize.x, 320f);
            float offset = (width + gap) * 0.5f;
            Vector2 size = new Vector2(width, m_ContinueButtonSize.y);
            primary.sizeDelta = size;
            primary.anchoredPosition = m_ContinueButtonPosition + Vector2.left * offset;
            if (m_SecondaryButton.transform is RectTransform secondary)
            {
                secondary.anchorMin = primary.anchorMin;
                secondary.anchorMax = primary.anchorMax;
                secondary.pivot = primary.pivot;
                secondary.sizeDelta = size;
                secondary.anchoredPosition = m_ContinueButtonPosition + Vector2.right * offset;
            }
        }

        private void ResolveReferences()
        {
            m_MyBet ??= FindDescendant(transform, "MyBet") as RectTransform;
            m_BetText ??= FindDescendant(transform, "Bet_text")?.GetComponent<TMP_Text>();
            m_MyOdds ??= FindDescendant(transform, "MyOdds") as RectTransform;
            m_OddsText ??= FindDescendant(transform, "Odds_Text")?.GetComponent<TMP_Text>();
            m_MyResult ??= FindDescendant(transform, "MyResult") as RectTransform;
            m_ResultText ??= FindDescendant(transform, "Result_Text")?.GetComponent<TMP_Text>();
            m_BettingsGroup ??= FindDescendant(transform, "Bettins_Group") as RectTransform;
            m_BettingBoxTemplate ??= FindDescendant(m_BettingsGroup, "Betting_Box")?.gameObject;
            m_ContinueButton ??= FindButton("Btn_Next") ?? FindFirstButton(transform);
            if (m_ContinueButton != null)
            {
                if (m_ContinueLabel == null)
                {
                    m_ContinueLabel = m_ContinueButton.GetComponentInChildren<TMP_Text>(true);
                    if (m_ContinueLabel != null)
                    {
                        m_DefaultContinueLabel = m_ContinueLabel.text;
                        EnableLabelAutoSize(m_ContinueLabel);
                    }
                }
                else if (m_DefaultContinueLabel == null)
                {
                    m_DefaultContinueLabel = m_ContinueLabel.text;
                }

                if (!m_HasContinueButtonLayout && m_ContinueButton.transform is RectTransform continueRect)
                {
                    m_ContinueButtonPosition = continueRect.anchoredPosition;
                    m_ContinueButtonSize = continueRect.sizeDelta;
                    m_HasContinueButtonLayout = true;
                }
            }
        }

        private void CacheSummaryStartPositions()
        {
            if (m_HasSummaryStartPositions || m_MyBet == null || m_MyOdds == null) return;
            m_MyBetStartPosition = m_MyBet.anchoredPosition;
            m_MyOddsStartPosition = m_MyOdds.anchoredPosition;
            m_HasSummaryStartPositions = true;
        }

        private static void ResetSummaryTransform(RectTransform target, Vector2 position)
        {
            if (target == null) return;
            target.gameObject.SetActive(true);
            target.anchoredPosition = position;
            target.localScale = Vector3.one;
            GetCanvasGroup(target).alpha = 1f;
        }

        private Button FindButton(string objectName)
        {
            Transform target = FindDescendant(transform, objectName);
            return target != null ? target.GetComponent<Button>() : null;
        }

        private static Button FindFirstButton(Transform root) => root == null ? null : root.GetComponentInChildren<Button>(true);

        private static CanvasGroup GetCanvasGroup(Component target)
        {
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            return group != null ? group : target.gameObject.AddComponent<CanvasGroup>();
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

        private static void KillSequence(ref Sequence sequence)
        {
            if (sequence != null && sequence.IsActive()) sequence.Kill(false);
            sequence = null;
        }

        private static string FormatFaction(FactionPrediction prediction) => prediction switch
        {
            FactionPrediction.Red => "\uB808\uB4DC",
            FactionPrediction.Blue => "\uBE14\uB8E8",
            FactionPrediction.Draw => "\uBB34\uC2B9\uBD80",
            _ => "\uBBF8\uC120\uD0DD"
        };

        private static string FormatRemainingTime(RemainingTimePrediction prediction) => prediction switch
        {
            RemainingTimePrediction.Seconds0To5 => "0~5\uCD08",
            RemainingTimePrediction.Seconds5To10 => "5~10\uCD08",
            RemainingTimePrediction.Seconds10To15 => "10~15\uCD08",
            RemainingTimePrediction.Seconds15To20 => "15~20\uCD08",
            _ => "20\uCD08 \uC774\uC0C1"
        };

        private static string FormatOddEven(OddEvenPrediction prediction) => prediction == OddEvenPrediction.Odd ? "\uD640" : "\uC9DD";

        private static string FormatFirstEliminatedColumn(FirstEliminatedColumnPrediction prediction) => prediction switch
        {
            FirstEliminatedColumnPrediction.RedFront => "\uB808\uB4DC / \uC804\uC5F4",
            FirstEliminatedColumnPrediction.RedBack => "\uB808\uB4DC / \uD6C4\uC5F4",
            FirstEliminatedColumnPrediction.BlueFront => "\uBE14\uB8E8 / \uC804\uC5F4",
            FirstEliminatedColumnPrediction.BlueBack => "\uBE14\uB8E8 / \uD6C4\uC5F4",
            _ => "-"
        };

        private static string FormatSurvivingRow(SurvivingRowPrediction prediction) => prediction switch
        {
            SurvivingRowPrediction.RedRow1 => "\uB808\uB4DC / 1\uD589",
            SurvivingRowPrediction.RedRow2 => "\uB808\uB4DC / 2\uD589",
            SurvivingRowPrediction.RedRow3 => "\uB808\uB4DC / 3\uD589",
            SurvivingRowPrediction.BlueRow1 => "\uBE14\uB8E8 / 1\uD589",
            SurvivingRowPrediction.BlueRow2 => "\uBE14\uB8E8 / 2\uD589",
            SurvivingRowPrediction.BlueRow3 => "\uBE14\uB8E8 / 3\uD589",
            _ => "-"
        };

        /// <summary>
        /// 최종 지급액이 아직 공개되지 않았다면 연출을 건너뛰어 금액을 먼저 보여 주고,
        /// 공개된 뒤의 입력만 다음 단계로 전달합니다.
        /// </summary>
        private void OnContinueButtonClicked()
        {
            SoundManager.Instance?.PlaySfx(SfxIds.ButtonPositive);
            if (!IsPayoutRevealed)
            {
                RevealFinalResultImmediately();
                return;
            }

            ContinueClicked?.Invoke();
        }

        private void OnSecondaryButtonClicked()
        {
            if (!IsPayoutRevealed) return;
            SoundManager.Instance?.PlaySfx(SfxIds.ButtonNegative);
            SecondaryClicked?.Invoke();
        }

        private void OnDisable() => CancelResultAnimation();

        protected override void OnDestroy()
        {
            CancelResultAnimation();
            if (m_ContinueButton != null) m_ContinueButton.onClick.RemoveListener(OnContinueButtonClicked);
            if (m_SecondaryButton != null) m_SecondaryButton.onClick.RemoveListener(OnSecondaryButtonClicked);
            ContinueClicked = null;
            SecondaryClicked = null;
            PayoutRevealCompleted = null;
            base.OnDestroy();
        }

        private readonly struct BetEntry
        {
            public readonly string Label;
            public readonly bool IsCorrect;

            public BetEntry(string label, bool isCorrect)
            {
                Label = label;
                IsCorrect = isCorrect;
            }
        }

        private sealed class BettingBoxView
        {
            private readonly TMP_Text m_Label;
            private readonly GameObject m_CorrectImage;
            private readonly GameObject m_WrongImage;
            private readonly CanvasGroup m_CanvasGroup;
            private readonly RectTransform m_RectTransform;
            private readonly BetEntry m_Entry;

            public GameObject Root { get; }

            public BettingBoxView(GameObject root, BetEntry entry)
            {
                Root = root;
                m_Entry = entry;
                m_Label = FindDescendant(root.transform, "Betting_Text")?.GetComponent<TMP_Text>();
                m_CorrectImage = FindDescendant(root.transform, "Correct_Image")?.gameObject;
                m_WrongImage = FindDescendant(root.transform, "Wrong _Image")?.gameObject;
                m_CanvasGroup = GetCanvasGroup(root.transform);
                m_RectTransform = root.transform as RectTransform;
            }

            public void Initialize()
            {
                if (m_Label != null) m_Label.text = m_Entry.Label;
                if (m_CorrectImage != null) m_CorrectImage.SetActive(false);
                if (m_WrongImage != null) m_WrongImage.SetActive(false);
                m_CanvasGroup.alpha = 0f;
                if (m_RectTransform != null) m_RectTransform.localScale = Vector3.one * 0.88f;
                Root.SetActive(false);
            }

            public void Reveal()
            {
                Root.SetActive(true);
                if (m_CorrectImage != null) m_CorrectImage.SetActive(m_Entry.IsCorrect);
                if (m_WrongImage != null) m_WrongImage.SetActive(!m_Entry.IsCorrect);
            }

            /// <summary>연출 없이 판정 표시를 완료 상태로 둡니다.</summary>
            public void RevealImmediately()
            {
                KillTween();
                Reveal();
                m_CanvasGroup.alpha = 1f;
                if (m_RectTransform != null) m_RectTransform.localScale = Vector3.one;
            }

            public Tween PlayRevealTween()
            {
                Sequence sequence = DOTween.Sequence().SetTarget(Root);
                sequence.Join(m_CanvasGroup.DOFade(1f, 0.2f));
                if (m_RectTransform != null)
                    sequence.Join(m_RectTransform.DOScale(1f, 0.24f).SetEase(Ease.OutBack));
                return sequence;
            }

            public void KillTween()
            {
                m_RectTransform?.DOKill();
                m_CanvasGroup?.DOKill();
            }
        }
    }
}
#endif
