#if UNITY_6000_0_OR_NEWER
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace InTheArena.UI
{
    /// <summary>
    /// 무료 연습판 배팅 화면의 한 줄 안내 띠입니다. 받은 문구를 정해진 두 자리 중 한 곳에 그리기만 하고,
    /// 어느 단계의 문구를 띄울지는 BettingPhase가 정합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UI_PracticeGuide : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_Text;
        [Tooltip("편성 비교·팀 선택 안내 자리입니다. 메인 베팅 줄 위쪽 빈칸입니다.")]
        [SerializeField] private Vector2 m_UpperPosition;
        [Tooltip("판돈 조절·확정 안내 자리입니다. 메인 베팅 줄 아래쪽 빈칸입니다.")]
        [SerializeField] private Vector2 m_LowerPosition;
        [SerializeField, Min(0f)] private float m_PopDuration = 0.2f;

        public string CurrentText => m_Text != null ? m_Text.text : string.Empty;
        public bool IsShown => gameObject.activeSelf;
        public bool IsLowerSlot { get; private set; }

        /// <summary>안내 한 줄을 위쪽 또는 아래쪽 자리에 띄웁니다.</summary>
        public void Show(string text, bool lowerSlot)
        {
            bool changed = !gameObject.activeSelf || IsLowerSlot != lowerSlot || CurrentText != text;
            IsLowerSlot = lowerSlot;
            if (m_Text != null) m_Text.text = text;
            if (transform is RectTransform rect)
            {
                rect.anchoredPosition = lowerSlot ? m_LowerPosition : m_UpperPosition;
            }

            gameObject.SetActive(true);
            if (changed) PlayPop();
        }

        public void Hide()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
            gameObject.SetActive(false);
        }

        /// <summary>줄이 바뀐 것을 알아보도록 살짝 커졌다 돌아옵니다.</summary>
        private void PlayPop()
        {
            // 편집 모드 테스트에서는 연출 없이 상태만 바꿉니다.
            if (!Application.isPlaying || m_PopDuration <= 0f) return;
            transform.DOKill();
            transform.localScale = Vector3.one * 1.08f;
            transform.DOScale(1f, m_PopDuration).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        private void OnDestroy()
        {
            transform.DOKill();
        }
    }
}
#endif
