#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InTheArena.UI
{
    /// <summary>
    /// 버튼을 길게 누르면 일정 간격으로 반복 입력을 보냅니다.
    /// 짧게 누른 한 번은 Button.onClick이 그대로 처리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UI_HoldRepeatTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Min(0.1f)] private float m_HoldDelay = 0.4f;
        [SerializeField, Min(0.02f)] private float m_RepeatInterval = 0.09f;
        [SerializeField] private Selectable m_Selectable;

        private bool m_IsHeld;
        private bool m_RepeatedThisPress;
        private float m_Timer;

        public event Action Repeated;

        /// <summary>
        /// 이번 누르기에서 반복 입력이 나갔으면 true를 반환하고 표시를 지웁니다.
        /// 손을 뗄 때 따라오는 클릭 한 번을 걸러내는 데 씁니다.
        /// </summary>
        public bool ConsumeRepeatedPress()
        {
            bool repeated = m_RepeatedThisPress;
            m_RepeatedThisPress = false;
            return repeated;
        }

        private void Awake()
        {
            if (m_Selectable == null)
            {
                m_Selectable = GetComponent<Selectable>();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            m_IsHeld = true;
            m_RepeatedThisPress = false;
            m_Timer = m_HoldDelay;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            m_IsHeld = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_IsHeld = false;
        }

        private void OnDisable()
        {
            m_IsHeld = false;
            m_RepeatedThisPress = false;
        }

        private void Update()
        {
            if (!m_IsHeld) return;

            // 한도에 닿아 버튼이 잠기면 반복도 멈춥니다.
            if (m_Selectable != null && !m_Selectable.IsInteractable())
            {
                m_IsHeld = false;
                return;
            }

            m_Timer -= Time.unscaledDeltaTime;
            if (m_Timer > 0f) return;

            m_Timer = m_RepeatInterval;
            m_RepeatedThisPress = true;
            Repeated?.Invoke();
        }
    }
}
#endif
