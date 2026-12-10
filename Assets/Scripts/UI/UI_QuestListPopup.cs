using System.Collections.Generic;
using InTheArena.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.UI
{
    /// <summary>
    /// 모든 일일·긴급 퀘스트와 NPC 미배정 항목을 함께 제공하는 보조 목록 팝업입니다.
    /// </summary>
    public sealed class UI_QuestListPopup : UI_Base
    {
        [SerializeField] private RectTransform m_ContentRoot;
        [SerializeField] private QuestListRowView m_RowPrefab;
        [SerializeField] private RectTransform m_EmergencyHeader;
        [SerializeField] private TMP_Text m_DailyEmptyText;
        [SerializeField] private TMP_Text m_EmergencyEmptyText;
        [SerializeField] private TMP_Text m_UnassignedText;
        [SerializeField] private Button m_CloseButton;

        private readonly List<QuestListRowView> m_Rows = new List<QuestListRowView>();

        /// <summary>
        /// 닫기 버튼 이벤트를 등록합니다.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();
            if (m_CloseButton != null)
            {
                m_CloseButton.onClick.AddListener(OnCloseClicked);
            }
        }

        /// <summary>
        /// 목록이 열릴 때 최신 저장 상태로 행을 다시 만듭니다.
        /// </summary>
        public override void OnOpened()
        {
            base.OnOpened();
            Rebuild();
        }

        /// <summary>
        /// 저장된 퀘스트 목록을 행 프리팹으로 다시 구성합니다.
        /// </summary>
        public void Rebuild()
        {
            ClearRows();
            IReadOnlyList<QuestView> daily = EventManager.Instance?.Quests?.GetDailyQuests();
            QuestView emergency = EventManager.Instance?.Quests?.GetEmergencyQuest();
            int dailyCount = daily?.Count ?? 0;
            int unassignedCount = 0;
            for (int i = 0; i < dailyCount; i++)
            {
                QuestView quest = daily[i];
                QuestListRowView row = AddRow(quest);
                row.transform.SetSiblingIndex(m_EmergencyHeader.GetSiblingIndex());
                if (IsUnassigned(quest))
                    unassignedCount++;
            }

            if (emergency != null)
            {
                AddRow(emergency);
                if (IsUnassigned(emergency))
                    unassignedCount++;
            }

            m_DailyEmptyText.gameObject.SetActive(dailyCount == 0);
            m_EmergencyEmptyText.gameObject.SetActive(emergency == null);

            if (m_UnassignedText != null)
            {
                m_UnassignedText.text = $"담당 NPC 없음 {unassignedCount:N0}";
                m_UnassignedText.gameObject.SetActive(unassignedCount > 0);
            }
        }

        private QuestListRowView AddRow(QuestView quest)
        {
            QuestListRowView row = Instantiate(m_RowPrefab, m_ContentRoot);
            row.Bind(this, quest);
            row.gameObject.SetActive(true);
            m_Rows.Add(row);
            return row;
        }

        private static bool IsUnassigned(QuestView quest)
        {
            return string.IsNullOrWhiteSpace(quest.AssignedNpcId) &&
                quest.Status != QuestStatus.Delivered &&
                quest.Status != QuestStatus.Failed &&
                quest.Status != QuestStatus.Expired;
        }

        /// <summary>
        /// 선택한 행과 같은 공통 퀘스트 정보 팝업을 엽니다.
        /// </summary>
        public void OpenQuest(string instanceId)
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenQuestInfo(instanceId);
            }
        }

        /// <summary>
        /// 다시 만들기 전에 기존 퀘스트 행 오브젝트를 정리합니다.
        /// </summary>
        private void ClearRows()
        {
            for (int i = 0; i < m_Rows.Count; i++)
            {
                if (m_Rows[i] != null)
                {
                    m_Rows[i].gameObject.SetActive(false);
                    Destroy(m_Rows[i].gameObject);
                }
            }

            m_Rows.Clear();
        }

        /// <summary>
        /// UIManager를 통해 목록 팝업을 닫습니다.
        /// </summary>
        private void OnCloseClicked()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseControl(this);
            }
        }

        /// <summary>
        /// 프리팹 파괴 시 닫기 버튼 이벤트 구독을 정리합니다.
        /// </summary>
        protected override void OnDestroy()
        {
            if (m_CloseButton != null)
            {
                m_CloseButton.onClick.RemoveListener(OnCloseClicked);
            }

            base.OnDestroy();
        }
    }
}
