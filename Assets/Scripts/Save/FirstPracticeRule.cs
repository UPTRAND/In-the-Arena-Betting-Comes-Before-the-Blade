namespace InTheArena.Save
{
    /// <summary>
    /// 첫 경기 개편 이후 생성한 저장에만 적용하는 필수 무료 연습 한 판의 규칙입니다.
    /// </summary>
    public static class FirstPracticeRule
    {
        /// <summary>이 스키마부터 새로 생성한 저장은 실전 전에 연습 한 판을 마쳐야 합니다.</summary>
        public const int RequiredSinceSchemaVersion = 7;

        /// <summary>연습 정산과 완료 저장이 끝났음을 기록하는 최초 1회 규칙 ID입니다.</summary>
        public const string CompletedRuleId = "tutorial:first-practice:v1";

        /// <summary>
        /// 개편 이후 생성했고 아직 연습을 마치지 않았으며 스테이지를 깬 적이 없는 저장인지 확인합니다.
        /// 개편 전 저장은 최초 생성 스키마가 낮아 기존 실전 입장 경로를 그대로 사용합니다.
        /// </summary>
        public static bool IsRequired(PlayerProgressState state)
        {
            return state != null
                && state.CreatedWithSchemaVersion >= RequiredSinceSchemaVersion
                && state.ClearedStageNumber <= 0
                && !state.HasCompletedOneShotRule(CompletedRuleId);
        }
    }
}
