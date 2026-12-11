#if UNITY_6000_0_OR_NEWER
namespace InTheArena.MainGame
{
    /// <summary>무료 연습판 배팅 화면에서 한 줄씩 보여주는 안내 단계입니다.</summary>
    public enum PracticeGuideStep
    {
        None = 0,
        CompareFormations = 1,
        PickTeam = 2,
        AdjustWager = 3,
        Confirm = 4
    }

    /// <summary>
    /// 무료 연습판 배팅 안내의 진행 상태입니다.
    /// 편성 비교 → 팀 선택 → 판돈 조절 → 확정 순서이며 플레이어 입력에 맞춰 다음 줄로 넘어갑니다.
    /// 화면은 CurrentStep만 읽고, 배팅 페이즈가 입력을 알립니다.
    /// </summary>
    public sealed class PracticeBettingGuide
    {
        /// <summary>
        /// 편성 비교 안내를 읽고 격자를 훑어볼 시간(초)입니다. 그 전에 팀을 고르면 바로 넘어갑니다.
        /// 4초에서는 한 줄을 읽자마자 다음 안내로 바뀌어 격자를 볼 틈이 없었습니다.
        /// </summary>
        public const float CompareReadSeconds = 6f;

        private float m_CompareElapsed;
        private bool m_CompareDone;
        private bool m_TeamPicked;
        private bool m_WagerAdjusted;
        private bool m_Confirmed;

        public PracticeGuideStep CurrentStep
        {
            get
            {
                if (m_Confirmed) return PracticeGuideStep.None;
                if (!m_TeamPicked)
                {
                    return m_CompareDone ? PracticeGuideStep.PickTeam : PracticeGuideStep.CompareFormations;
                }

                return m_WagerAdjusted ? PracticeGuideStep.Confirm : PracticeGuideStep.AdjustWager;
            }
        }

        /// <summary>편성 비교 안내가 떠 있는 동안 시간을 흘립니다. 단계가 바뀌면 true를 반환합니다.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (m_CompareDone || m_Confirmed || deltaSeconds <= 0f) return false;

            PracticeGuideStep before = CurrentStep;
            m_CompareElapsed += deltaSeconds;
            if (m_CompareElapsed >= CompareReadSeconds) m_CompareDone = true;
            return before != CurrentStep;
        }

        /// <summary>메인 베팅의 팀 선택 여부를 알립니다. 선택을 풀면 팀 선택 안내로 돌아갑니다.</summary>
        public bool SetTeamPicked(bool picked)
        {
            PracticeGuideStep before = CurrentStep;
            m_TeamPicked = picked;
            if (picked) m_CompareDone = true;
            return before != CurrentStep;
        }

        /// <summary>판돈을 한 번이라도 고쳤음을 알립니다.</summary>
        public bool NotifyWagerAdjusted()
        {
            PracticeGuideStep before = CurrentStep;
            m_WagerAdjusted = true;
            return before != CurrentStep;
        }

        /// <summary>배팅을 확정했음을 알립니다. 이후에는 안내를 띄우지 않습니다.</summary>
        public bool NotifyConfirmed()
        {
            PracticeGuideStep before = CurrentStep;
            m_Confirmed = true;
            return before != CurrentStep;
        }

        /// <summary>판돈 조절과 확정 안내는 메인 베팅 줄 아래, 판돈 영역 바로 위에 띄웁니다.</summary>
        public static bool UsesLowerSlot(PracticeGuideStep step)
        {
            return step == PracticeGuideStep.AdjustWager || step == PracticeGuideStep.Confirm;
        }

        /// <summary>
        /// 단계별 한 줄 안내입니다. 앞의 화살표는 띠에서 봐야 할 곳의 방향입니다.
        /// 편성 비교 줄은 실제 편성에서 만들어 대진을 고쳐도 문구가 어긋나지 않게 합니다.
        /// </summary>
        public static string BuildText(
            PracticeGuideStep step,
            FormationSummary red,
            FormationSummary blue,
            int winMultiplier)
        {
            switch (step)
            {
                case PracticeGuideStep.CompareFormations:
                    return $"▲ {BuildFormationLine(red, blue)}";
                case PracticeGuideStep.PickTeam:
                    return "▼ 이길 것 같은 팀을 골라 보세요";
                case PracticeGuideStep.AdjustWager:
                    return winMultiplier > 1
                        ? $"▼ 지폐를 눌러 판돈을 올려 보세요 · 맞히면 {winMultiplier}배"
                        : "▼ 지폐를 눌러 판돈을 올려 보세요";
                case PracticeGuideStep.Confirm:
                    return "▼ 도장을 누르면 배팅이 확정되고 경기가 시작됩니다";
                default:
                    return string.Empty;
            }
        }

        internal static string BuildFormationLine(FormationSummary red, FormationSummary blue)
        {
            string redStrength = red.DescribeStrength();
            string blueStrength = blue.DescribeStrength();
            if (redStrength == null || blueStrength == null)
            {
                return "양 팀의 유닛과 배치를 비교해 보세요";
            }

            return $"레드는 {redStrength}, 블루는 {blueStrength}이 강점입니다";
        }
    }
}
#endif
