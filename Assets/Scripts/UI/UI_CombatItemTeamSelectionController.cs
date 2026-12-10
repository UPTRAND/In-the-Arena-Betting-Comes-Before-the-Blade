#if UNITY_6000_0_OR_NEWER
using System;
using InTheArena.MainGame;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.UI
{
    /// <summary>무승부 베팅에서 실제 효과를 받을 팀만 선택합니다.</summary>
    public sealed class UI_CombatItemTeamSelectionController : MonoBehaviour
    {
        [SerializeField] private Image m_ItemIcon;
        [SerializeField] private TMP_Text m_ItemNameText;
        [SerializeField] private Button m_RedButton;
        [SerializeField] private Button m_BlueButton;
        [SerializeField] private Button m_CancelButton;
        [SerializeField] private Button m_CloseButton;
        [SerializeField] private Button m_Backdrop;
        private CombatPhase m_CombatPhase;
        private bool m_ButtonsBound;

        public bool IsSelecting { get; private set; }
        public event Action<Team> TeamConfirmed;
        public event Action SelectionCanceled;

        public bool BeginSelection(ItemType itemType, CombatPhase combatPhase, ItemData itemData = null)
        {
            if (IsSelecting || combatPhase == null ||
                (itemType != ItemType.Meteor && itemType != ItemType.Mercenary) ||
                !combatPhase.CanCommitGroundTargetItem() || !combatPhase.BeginItemCastingSlowMotion())
                return false;

            m_CombatPhase = combatPhase;
            IsSelecting = true;
            if (m_ItemIcon != null)
            {
                m_ItemIcon.sprite = itemData?.Icon;
                m_ItemIcon.enabled = m_ItemIcon.sprite != null;
            }

            if (m_ItemNameText != null)
            {
                m_ItemNameText.text = string.IsNullOrWhiteSpace(itemData?.ItemName)
                    ? (itemType == ItemType.Meteor ? "메테오" : "용병 고용")
                    : itemData.ItemName;
            }
            BindButtons();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            return true;
        }

        public void ChooseTeam(Team team)
        {
            if (!IsSelecting) return;
            if (m_CombatPhase == null || !m_CombatPhase.CanUseTeamItem(team))
            {
                CancelSelection();
                return;
            }
            FinishSelection();
            TeamConfirmed?.Invoke(team);
        }

        public void CancelSelection()
        {
            if (!IsSelecting) return;
            FinishSelection();
            SelectionCanceled?.Invoke();
        }

        public void AbortSelection() => FinishSelection();

        private void FinishSelection()
        {
            IsSelecting = false;
            CombatPhase phase = m_CombatPhase;
            m_CombatPhase = null;
            phase?.EndItemCastingSlowMotion();
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (IsSelecting && (m_CombatPhase == null || !m_CombatPhase.CanCommitGroundTargetItem()))
                CancelSelection();
        }

        private void OnDisable()
        {
            if (IsSelecting) CancelSelection();
        }

        private void OnDestroy()
        {
            if (IsSelecting) CancelSelection();
        }

        private void BindButtons()
        {
            if (m_ButtonsBound) return;
            if (m_RedButton != null) m_RedButton.onClick.AddListener(() => ChooseTeam(Team.Red));
            if (m_BlueButton != null) m_BlueButton.onClick.AddListener(() => ChooseTeam(Team.Blue));
            if (m_CancelButton != null) m_CancelButton.onClick.AddListener(CancelSelection);
            if (m_CloseButton != null) m_CloseButton.onClick.AddListener(CancelSelection);
            if (m_Backdrop != null) m_Backdrop.onClick.AddListener(CancelSelection);
            m_ButtonsBound = true;
        }

        public static UI_CombatItemTeamSelectionController Create(Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>("UI/UI_CombatItemTeamSelection");
            if (prefab == null)
            {
                Debug.LogError("UI_CombatItemTeamSelection 프리팹을 찾을 수 없습니다.");
                return null;
            }

            return Instantiate(prefab, parent, false).GetComponent<UI_CombatItemTeamSelectionController>();
        }
    }
}
#endif
