#if UNITY_6000_0_OR_NEWER
using System.Collections.Generic;
using InTheArena.Unit;

namespace InTheArena.MainGame
{
    /// <summary>
    /// 팀 편성 격자(2열 × 3행)의 칸 번호 규칙입니다. 칸 번호는 행 * 2 + 열이고 1행이 맨 위입니다.
    /// 앞줄은 상대와 마주 보는 열로, 레드는 오른쪽 열, 블루는 왼쪽 열입니다.
    /// 배팅 미리보기, 전투 배치, 레벨 생성 규칙이 이 기준을 함께 씁니다.
    /// </summary>
    public static class FormationLayout
    {
        public const int ColumnCount = 2;
        public const int RowCount = 3;
        public const int CellCount = ColumnCount * RowCount;

        public static int GetRow(int cellIndex) => cellIndex / ColumnCount;

        public static int GetColumn(int cellIndex) => cellIndex % ColumnCount;

        /// <summary>해당 칸이 상대와 마주 보는 앞줄인지 여부입니다.</summary>
        public static bool IsFrontCell(Team team, int cellIndex)
        {
            return GetColumn(cellIndex) == GetFrontColumn(team);
        }

        /// <summary>행과 앞줄·뒷줄로 칸 번호를 구합니다.</summary>
        public static int GetCellIndex(Team team, int row, bool front)
        {
            int frontColumn = GetFrontColumn(team);
            int column = front ? frontColumn : ColumnCount - 1 - frontColumn;
            return row * ColumnCount + column;
        }

        private static int GetFrontColumn(Team team)
        {
            return team == Team.Red ? ColumnCount - 1 : 0;
        }
    }

    /// <summary>
    /// 한 팀 편성을 앞줄과 뒷줄로 나눠 읽은 요약입니다.
    /// 연습판 안내가 양 팀의 편성 차이를 한 줄로 말할 때 씁니다.
    /// </summary>
    public readonly struct FormationSummary
    {
        public FormationSummary(int frontCount, int backCount, UnitData frontUnit, UnitData backUnit)
        {
            FrontCount = frontCount;
            BackCount = backCount;
            FrontUnit = frontUnit;
            BackUnit = backUnit;
        }

        public int FrontCount { get; }
        public int BackCount { get; }

        /// <summary>앞줄이 한 종류의 유닛으로만 채워졌을 때 그 유닛입니다. 섞여 있거나 비었으면 null입니다.</summary>
        public UnitData FrontUnit { get; }

        /// <summary>뒷줄이 한 종류의 유닛으로만 채워졌을 때 그 유닛입니다. 섞여 있거나 비었으면 null입니다.</summary>
        public UnitData BackUnit { get; }

        /// <summary>앞줄과 뒷줄 중 유닛이 더 많이 선 줄이 있는지 여부입니다.</summary>
        public bool HasStrength => FrontCount != BackCount;

        public static FormationSummary Create(IReadOnlyList<TeamUnitDeployment> deployments, Team team)
        {
            int frontCount = 0;
            int backCount = 0;
            UnitData frontUnit = null;
            UnitData backUnit = null;
            bool frontMixed = false;
            bool backMixed = false;

            if (deployments != null)
            {
                for (int i = 0; i < deployments.Count; i++)
                {
                    TeamUnitDeployment deployment = deployments[i];
                    if (deployment?.Units == null) continue;

                    bool isFront = FormationLayout.IsFrontCell(team, deployment.CellIndex);
                    for (int unitIndex = 0; unitIndex < deployment.Units.Count; unitIndex++)
                    {
                        UnitData unit = deployment.Units[unitIndex];
                        if (unit == null) continue;

                        if (isFront)
                        {
                            frontMixed |= frontCount > 0 && frontUnit != unit;
                            frontUnit = unit;
                            frontCount++;
                        }
                        else
                        {
                            backMixed |= backCount > 0 && backUnit != unit;
                            backUnit = unit;
                            backCount++;
                        }
                    }
                }
            }

            return new FormationSummary(
                frontCount,
                backCount,
                frontMixed ? null : frontUnit,
                backMixed ? null : backUnit);
        }

        /// <summary>
        /// "앞줄 기사 2명"처럼 유닛이 더 많이 선 줄을 말합니다. 앞뒤가 같은 수면 null입니다.
        /// 그 줄에 여러 종류가 섞여 있으면 유닛 이름은 빼고 수만 말합니다.
        /// </summary>
        public string DescribeStrength()
        {
            if (!HasStrength) return null;

            bool front = FrontCount > BackCount;
            string line = front ? "앞줄" : "뒷줄";
            UnitData unit = front ? FrontUnit : BackUnit;
            int count = front ? FrontCount : BackCount;
            return unit != null
                ? $"{line} {unit.DisplayName} {count}명"
                : $"{line} {count}명";
        }
    }
}
#endif
