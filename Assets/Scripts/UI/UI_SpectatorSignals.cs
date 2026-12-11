#if UNITY_6000_0_OR_NEWER
using System.Globalization;
using DG.Tweening;
using InTheArena.MainGame;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.UI
{
    /// <summary>
    /// 전투 HUD에서 내가 건 팀을 계속 표시하고, 한 팀의 앞줄이 무너지는 장면을 짧게 알립니다.
    /// 배속을 바꿔도 같은 길이로 읽히도록 신호 연출은 실제 시간으로 재생합니다.
    /// 언제 알릴지는 전투 단계가 정하고, 이 뷰는 받은 장면을 한 번 보여주기만 합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UI_SpectatorSignals : MonoBehaviour
    {
        [Header("My Bet")]
        [SerializeField] private RectTransform m_BetBadge;
        [SerializeField] private TMP_Text m_BetBadgeText;
        [Tooltip("건 팀의 생존 막대 바로 위입니다. 유닛을 가리지 않는 자리이며, 무승부는 같은 줄의 타이머 위 가운데에 둡니다.")]
        [SerializeField] private Vector2 m_RedBadgePosition;
        [SerializeField] private Vector2 m_BlueBadgePosition;
        [SerializeField] private Vector2 m_DrawBadgePosition;
        [Tooltip("전투 상황 격자의 팀 이름 아래에 켜는 내 배팅 표시입니다.")]
        [SerializeField] private GameObject m_RedGridTag;
        [SerializeField] private GameObject m_BlueGridTag;

        [Header("Front Line Signal")]
        [SerializeField] private RectTransform m_Signal;
        [SerializeField] private Image m_SignalBackground;
        [SerializeField] private TMP_Text m_SignalTitle;
        [SerializeField] private TMP_Text m_SignalDetail;
        [Tooltip("신호 띠를 바로 위에 올려놓을 영역입니다. 화면 비율에 따라 아이템 바가 움직여도 전장 아래쪽에 머뭅니다.")]
        [SerializeField] private RectTransform m_SignalFloor;
        [SerializeField, Min(0f)] private float m_SignalFloorGap = 10f;
        [SerializeField] private RectTransform m_RedBar;
        [SerializeField] private RectTransform m_BlueBar;
        [Tooltip("신호가 완전히 보이는 시간(초)입니다. 배속과 무관한 실제 시간입니다.")]
        [SerializeField, Min(0.1f)] private float m_SignalHoldSeconds = 1.3f;
        [SerializeField] private Color m_RedSignalColor = new Color(0.62f, 0.13f, 0.11f, 0.94f);
        [SerializeField] private Color m_BlueSignalColor = new Color(0.12f, 0.33f, 0.66f, 0.94f);

        private static readonly Vector3[] s_Corners = new Vector3[4];

        private CanvasGroup m_SignalGroup;
        private Sequence m_SignalSequence;
        private Tween m_BarTween;
        private RectTransform m_PunchedBar;

        /// <summary>지금 표시 중인 내 메인 배팅입니다. 표시가 없으면 NotSelected입니다.</summary>
        public FactionPrediction ShownBet { get; private set; } = FactionPrediction.NotSelected;

        public bool IsBetShown => m_BetBadge != null && m_BetBadge.gameObject.activeSelf;
        public string BetText => m_BetBadgeText != null ? m_BetBadgeText.text : string.Empty;
        public Vector2 BetBadgePosition => m_BetBadge != null ? m_BetBadge.anchoredPosition : Vector2.zero;
        public bool IsRedGridTagShown => m_RedGridTag != null && m_RedGridTag.activeSelf;
        public bool IsBlueGridTagShown => m_BlueGridTag != null && m_BlueGridTag.activeSelf;

        public bool IsSignalShown => m_Signal != null && m_Signal.gameObject.activeSelf;
        public string SignalTitle => m_SignalTitle != null ? m_SignalTitle.text : string.Empty;
        public string SignalDetail => m_SignalDetail != null ? m_SignalDetail.text : string.Empty;

        /// <summary>이 뷰가 만들어진 뒤 신호를 재생한 횟수입니다.</summary>
        public int SignalPlayCount { get; private set; }

        /// <summary>확정한 메인 배팅을 건 팀의 생존 막대 아래와 전투 상황 격자에 표시합니다.</summary>
        public void ShowBet(FactionPrediction faction, int wagerCall, string unitLabel)
        {
            ShownBet = faction;
            bool hasBet = faction != FactionPrediction.NotSelected;

            if (m_BetBadge != null)
            {
                m_BetBadge.gameObject.SetActive(hasBet);
                if (hasBet)
                {
                    m_BetBadge.anchoredPosition = faction switch
                    {
                        FactionPrediction.Red => m_RedBadgePosition,
                        FactionPrediction.Blue => m_BlueBadgePosition,
                        _ => m_DrawBadgePosition
                    };
                }
            }

            if (m_BetBadgeText != null)
            {
                m_BetBadgeText.text = hasBet ? BuildBetText(faction, wagerCall, unitLabel) : string.Empty;
            }

            if (m_RedGridTag != null) m_RedGridTag.SetActive(faction == FactionPrediction.Red);
            if (m_BlueGridTag != null) m_BlueGridTag.SetActive(faction == FactionPrediction.Blue);
        }

        public void ClearBet() => ShowBet(FactionPrediction.NotSelected, 0, null);

        /// <summary>
        /// 앞줄이 무너진 팀을 팀 색 띠와 소리로 한 번 알리고, 그 팀의 생존 막대를 흔듭니다.
        /// 내가 건 팀인지 상대 팀인지에 따라 둘째 줄 문구가 달라집니다.
        /// </summary>
        public void PlayFrontLineCollapse(Team collapsedTeam, FactionPrediction myBet)
        {
            if (collapsedTeam != Team.Red && collapsedTeam != Team.Blue) return;

            SignalPlayCount++;
            if (m_SignalTitle != null) m_SignalTitle.text = BuildCollapseTitle(collapsedTeam);
            if (m_SignalDetail != null) m_SignalDetail.text = BuildCollapseDetail(collapsedTeam, myBet);
            if (m_SignalBackground != null)
            {
                m_SignalBackground.color = collapsedTeam == Team.Red ? m_RedSignalColor : m_BlueSignalColor;
            }

            SoundManager.Instance?.PlaySfx(SfxIds.FrontLineBreak);

            KillSignalTweens();
            if (m_Signal == null) return;

            PlaceSignalAboveFloor();
            m_Signal.gameObject.SetActive(true);
            CanvasGroup group = GetSignalGroup();
            if (!Application.isPlaying)
            {
                group.alpha = 1f;
                m_Signal.localScale = Vector3.one;
                return;
            }

            group.alpha = 0f;
            m_Signal.localScale = Vector3.one * 0.82f;
            // 전투 배속은 Time.timeScale을 바꾸므로, 실제 시간으로 재생해야 3배속에서도 읽힙니다.
            m_SignalSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            m_SignalSequence.Append(group.DOFade(1f, 0.12f));
            m_SignalSequence.Join(m_Signal.DOScale(1f, 0.22f).SetEase(Ease.OutBack));
            m_SignalSequence.AppendInterval(m_SignalHoldSeconds);
            m_SignalSequence.Append(group.DOFade(0f, 0.35f));
            m_SignalSequence.OnComplete(() =>
            {
                if (m_Signal != null) m_Signal.gameObject.SetActive(false);
            });

            RectTransform bar = collapsedTeam == Team.Red ? m_RedBar : m_BlueBar;
            if (bar != null)
            {
                m_PunchedBar = bar;
                m_BarTween = bar.DOPunchScale(Vector3.one * 0.14f, 0.4f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
            }
        }

        /// <summary>재생 중인 신호를 즉시 지웁니다. 라운드가 바뀌거나 HUD가 닫힐 때 호출합니다.</summary>
        public void HideSignal()
        {
            KillSignalTweens();
            if (m_Signal != null) m_Signal.gameObject.SetActive(false);
        }

        /// <summary>
        /// 신호 띠의 아래 가장자리를 아이템 바 위쪽에 맞춥니다. 유닛이 서지 않는 전장 아래쪽이라 전투를 가리지 않습니다.
        /// </summary>
        private void PlaceSignalAboveFloor()
        {
            if (m_Signal == null || m_SignalFloor == null) return;
            if (m_Signal.parent is not RectTransform parent) return;

            m_SignalFloor.GetWorldCorners(s_Corners);
            float floorTop = parent.InverseTransformPoint(s_Corners[1]).y;
            Vector3 position = m_Signal.localPosition;
            position.y = floorTop + m_SignalFloorGap + m_Signal.rect.height * m_Signal.pivot.y;
            m_Signal.localPosition = position;
        }

        public static string BuildBetText(FactionPrediction faction, int wagerCall, string unitLabel)
        {
            string unit = string.IsNullOrEmpty(unitLabel) ? "Col" : unitLabel;
            string wager = Mathf.Max(0, wagerCall).ToString("N0", CultureInfo.InvariantCulture);
            return faction switch
            {
                FactionPrediction.Red => $"▼ 내 배팅 · 레드 {wager} {unit}",
                FactionPrediction.Blue => $"▼ 내 배팅 · 블루 {wager} {unit}",
                FactionPrediction.Draw => $"내 배팅 · 무승부 {wager} {unit}",
                _ => string.Empty
            };
        }

        public static string BuildCollapseTitle(Team collapsedTeam)
        {
            return collapsedTeam switch
            {
                Team.Red => "레드 앞줄 붕괴!",
                Team.Blue => "블루 앞줄 붕괴!",
                _ => string.Empty
            };
        }

        public static string BuildCollapseDetail(Team collapsedTeam, FactionPrediction myBet)
        {
            if (collapsedTeam != Team.Red && collapsedTeam != Team.Blue) return string.Empty;

            bool betOnRed = myBet == FactionPrediction.Red;
            bool betOnBlue = myBet == FactionPrediction.Blue;
            if (!betOnRed && !betOnBlue) return "뒷줄이 드러났습니다";

            bool mine = (collapsedTeam == Team.Red) == betOnRed;
            return mine ? "내가 건 팀의 뒷줄이 드러났습니다" : "상대 팀의 뒷줄이 드러났습니다";
        }

        private CanvasGroup GetSignalGroup()
        {
            if (m_SignalGroup == null)
            {
                m_SignalGroup = m_Signal.GetComponent<CanvasGroup>();
                if (m_SignalGroup == null) m_SignalGroup = m_Signal.gameObject.AddComponent<CanvasGroup>();
                m_SignalGroup.blocksRaycasts = false;
                m_SignalGroup.interactable = false;
            }

            return m_SignalGroup;
        }

        private void KillSignalTweens()
        {
            if (m_SignalSequence != null && m_SignalSequence.IsActive()) m_SignalSequence.Kill(false);
            m_SignalSequence = null;

            if (m_BarTween != null && m_BarTween.IsActive()) m_BarTween.Kill(false);
            m_BarTween = null;
            if (m_PunchedBar != null) m_PunchedBar.localScale = Vector3.one;
            m_PunchedBar = null;
        }

        // 비활성화되는 도중에는 자식의 활성 상태를 바꾸지 않고 연출만 멈춥니다. 띠는 HUD가 닫히며 지웁니다.
        private void OnDisable() => KillSignalTweens();
    }
}
#endif
