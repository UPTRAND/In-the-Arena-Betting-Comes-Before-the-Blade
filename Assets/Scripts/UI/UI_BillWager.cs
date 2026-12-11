#if UNITY_6000_0_OR_NEWER
using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.UI
{
    /// <summary>
    /// 지폐 지갑과 배팅표가 그릴 상태입니다. 판돈 초안이 유일한 기준이며 뷰는 받은 값을 그대로 보여줍니다.
    /// </summary>
    public readonly struct BillWagerViewState
    {
        public int WagerCall { get; }
        public int StepCall { get; }
        public bool CanAdd { get; }
        public bool CanRemove { get; }

        /// <summary>배팅표에 올라간 지폐 장수입니다.</summary>
        public int BillCount => StepCall > 0 ? Mathf.Max(0, WagerCall) / StepCall : 0;

        public BillWagerViewState(int wagerCall, int stepCall, bool canAdd, bool canRemove)
        {
            WagerCall = wagerCall;
            StepCall = stepCall;
            CanAdd = canAdd;
            CanRemove = canRemove;
        }
    }

    /// <summary>
    /// 지갑의 지폐를 눌러 판돈을 올리고 내리는 입력 뷰입니다.
    /// 입력은 요청 이벤트로만 내보내고, 금액과 한도는 배팅 페이즈가 정한 상태를 받아 그립니다.
    /// 지폐가 날아가는 연출은 이미 바뀐 상태를 보여줄 뿐 금액을 바꾸지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UI_BillWager : MonoBehaviour
    {
        [Header("Buttons")]
        [SerializeField] private Button m_AddBillButton;
        [SerializeField] private Button m_RemoveBillButton;
        [SerializeField] private TMP_Text m_AddBillLabel;
        [SerializeField] private TMP_Text m_RemoveBillLabel;

        [Header("Bills")]
        [Tooltip("지갑 쪽 지폐 그림입니다. 지폐가 날아가는 시작점이자 첫 조작을 알리는 강조 대상입니다.")]
        [SerializeField] private RectTransform m_WalletBill;
        [Tooltip("배팅표에 쌓이는 지폐 그림입니다. 앞에서부터 판돈 장수만큼 켭니다.")]
        [SerializeField] private Image[] m_TableBills = Array.Empty<Image>();
        [SerializeField] private TMP_Text m_TableCountText;
        [SerializeField] private RectTransform m_FlyLayer;

        [Header("Motion")]
        [SerializeField, Min(0.05f)] private float m_MoveDuration = 0.22f;
        [SerializeField, Min(1)] private int m_MaxFlyingBills = 8;

        private BillWagerViewState m_State;
        private UI_HoldRepeatTrigger m_AddHold;
        private UI_HoldRepeatTrigger m_RemoveHold;
        private bool m_IsBound;
        private int m_InFlightToTable;

        /// <summary>지폐 한 장을 배팅표로 올려 달라는 요청입니다.</summary>
        public event Action AddRequested;

        /// <summary>지폐 한 장을 지갑으로 되돌려 달라는 요청입니다.</summary>
        public event Action RemoveRequested;

        public Button AddBillButton => m_AddBillButton;
        public Button RemoveBillButton => m_RemoveBillButton;
        public RectTransform AttentionTarget => m_WalletBill;

        /// <summary>지금 배팅표에 그려진 지폐 수입니다. 날아가는 중인 지폐는 도착한 뒤에 셉니다.</summary>
        public int VisibleTableBillCount { get; private set; }

        /// <summary>마지막으로 받은 표시 상태입니다.</summary>
        public BillWagerViewState State => m_State;

        private void OnEnable()
        {
            Bind();
            RefreshStack();
        }

        private void OnDisable()
        {
            ClearFlyingBills();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>버튼과 길게 누르기 입력을 한 번만 연결합니다.</summary>
        public void Bind()
        {
            if (m_IsBound) return;
            m_IsBound = true;

            if (m_AddBillButton != null)
            {
                m_AddBillButton.onClick.AddListener(OnAddClicked);
                m_AddHold = m_AddBillButton.GetComponent<UI_HoldRepeatTrigger>();
                if (m_AddHold != null) m_AddHold.Repeated += RequestAdd;
            }

            if (m_RemoveBillButton != null)
            {
                m_RemoveBillButton.onClick.AddListener(OnRemoveClicked);
                m_RemoveHold = m_RemoveBillButton.GetComponent<UI_HoldRepeatTrigger>();
                if (m_RemoveHold != null) m_RemoveHold.Repeated += RequestRemove;
            }
        }

        private void Unbind()
        {
            if (!m_IsBound) return;
            m_IsBound = false;

            if (m_AddBillButton != null) m_AddBillButton.onClick.RemoveListener(OnAddClicked);
            if (m_RemoveBillButton != null) m_RemoveBillButton.onClick.RemoveListener(OnRemoveClicked);
            if (m_AddHold != null) m_AddHold.Repeated -= RequestAdd;
            if (m_RemoveHold != null) m_RemoveHold.Repeated -= RequestRemove;
            m_AddHold = null;
            m_RemoveHold = null;
        }

        /// <summary>판돈 초안과 한도를 화면에 반영합니다. 버튼 잠금은 여기서 받은 값만 따릅니다.</summary>
        public void Render(BillWagerViewState state)
        {
            Bind();
            m_State = state;

            if (m_AddBillButton != null) m_AddBillButton.interactable = state.CanAdd;
            if (m_RemoveBillButton != null) m_RemoveBillButton.interactable = state.CanRemove;
            if (m_AddBillLabel != null) m_AddBillLabel.text = $"+{state.StepCall} Col";
            if (m_RemoveBillLabel != null) m_RemoveBillLabel.text = $"-{state.StepCall} Col";
            if (m_TableCountText != null) m_TableCountText.text = $"×{state.BillCount}";
            RefreshStack();
        }

        /// <summary>새 라운드를 열 때 남아 있는 이동 연출을 지우고 현재 상태만 남깁니다.</summary>
        public void ResetVisuals()
        {
            ClearFlyingBills();
            RefreshStack();
        }

        /// <summary>
        /// 방금 바뀐 상태에 맞춰 지폐 한 장이 지갑과 배팅표 사이를 이동하는 모습을 보여줍니다.
        /// 금액은 이미 반영된 뒤이므로 연출을 건너뛰어도 결과는 같습니다.
        /// </summary>
        public void PlayBillMove(bool toTable)
        {
            int slotCount = m_TableBills != null ? m_TableBills.Length : 0;
            if (!Application.isPlaying || !isActiveAndEnabled || slotCount == 0 ||
                m_WalletBill == null || m_FlyLayer == null || m_TableBills[0] == null ||
                m_FlyLayer.childCount >= m_MaxFlyingBills)
            {
                RefreshStack();
                return;
            }

            // 올릴 때는 방금 생긴 맨 위 지폐 자리로, 내릴 때는 방금 사라진 자리에서 출발합니다.
            int billCount = m_State.BillCount;
            int slotIndex = Mathf.Clamp((toTable ? billCount : billCount + 1) - 1, 0, slotCount - 1);
            Image slot = m_TableBills[slotIndex] != null ? m_TableBills[slotIndex] : m_TableBills[0];
            Vector3 walletPosition = m_WalletBill.position;
            Vector3 tablePosition = slot.rectTransform.position;

            GameObject flying = Instantiate(m_TableBills[0].gameObject, m_FlyLayer);
            flying.name = "FlyingBill";
            flying.SetActive(true);
            Image flyingImage = flying.GetComponent<Image>();
            if (flyingImage != null)
            {
                flyingImage.enabled = true;
                flyingImage.raycastTarget = false;
            }

            Transform flyingTransform = flying.transform;
            flyingTransform.position = toTable ? walletPosition : tablePosition;
            flyingTransform.localScale = Vector3.one;

            if (toTable) m_InFlightToTable++;
            RefreshStack();

            flyingTransform
                .DOMove(toTable ? tablePosition : walletPosition, m_MoveDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(flying, LinkBehaviour.KillOnDestroy)
                .OnComplete(() => OnBillArrived(flying, toTable, slot));
        }

        private void OnBillArrived(GameObject flying, bool toTable, Image slot)
        {
            if (flying != null) Destroy(flying);
            if (!toTable) return;

            m_InFlightToTable = Mathf.Max(0, m_InFlightToTable - 1);
            RefreshStack();
            if (slot == null || !slot.enabled) return;

            RectTransform slotRect = slot.rectTransform;
            slotRect.DOKill();
            slotRect.localScale = Vector3.one;
            slotRect.DOPunchScale(Vector3.one * 0.18f, 0.16f, 1, 0f).SetUpdate(true);
        }

        private void ClearFlyingBills()
        {
            m_InFlightToTable = 0;
            if (m_FlyLayer == null) return;

            for (int i = m_FlyLayer.childCount - 1; i >= 0; i--)
            {
                GameObject child = m_FlyLayer.GetChild(i).gameObject;
                child.transform.DOKill();
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        /// <summary>판돈 장수만큼 배팅표의 지폐를 켭니다. 날아오는 지폐는 도착할 때까지 자리만 비워 둡니다.</summary>
        private void RefreshStack()
        {
            int slotCount = m_TableBills != null ? m_TableBills.Length : 0;
            int visible = Mathf.Clamp(Mathf.Min(m_State.BillCount, slotCount) - m_InFlightToTable, 0, slotCount);
            for (int i = 0; i < slotCount; i++)
            {
                if (m_TableBills[i] != null) m_TableBills[i].enabled = i < visible;
            }
            VisibleTableBillCount = visible;
        }

        private void OnAddClicked()
        {
            // 길게 눌러 반복 입력이 나간 뒤 손을 떼며 생기는 클릭은 세지 않습니다.
            if (m_AddHold != null && m_AddHold.ConsumeRepeatedPress()) return;
            RequestAdd();
        }

        private void OnRemoveClicked()
        {
            if (m_RemoveHold != null && m_RemoveHold.ConsumeRepeatedPress()) return;
            RequestRemove();
        }

        private void RequestAdd()
        {
            AddRequested?.Invoke();
        }

        private void RequestRemove()
        {
            RemoveRequested?.Invoke();
        }
    }
}
#endif
