#if UNITY_EDITOR && UNITY_6000_0_OR_NEWER
using System.Collections.Generic;
using System.Reflection;
using InTheArena.UI;
using InTheArena.Unit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.MainGame.Editor
{
    /// <summary>
    /// 첫 대진(무료 연습판과 레벨 1 첫 경기)의 편성과,
    /// 배팅 화면에서 미리 본 유닛·위치가 전투 배치와 같은지를 검증합니다.
    /// </summary>
    public sealed class FirstMatchupTests
    {
        private const string PracticeStagePath = "Assets/ScriptableObject/Stage/Practice/StageData_Practice.asset";
        private const string PracticeRoundPath = "Assets/ScriptableObject/Round/Practice/RoundData_Practice_Round01.asset";
        private const string Level01StagePath = "Assets/ScriptableObject/Stage/LevelDesign/StageData_Level01_RoyalKnights.asset";
        private const string Level01OpeningRoundPath = "Assets/ScriptableObject/Round/LevelDesign/Stage01/RoundData_Stage01_Round01.asset";
        private const string LobbyStagePanelPrefabPath = "Assets/Prefabs/UI/Panel/UI_LobbyStagePanel.prefab";
        private const string BettingPrefabPath = "Assets/Prefabs/UI/Panel/UI_BettingPhase.prefab";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void Level1StartsWithTheOpeningRoundAndIsListedInTheLobby()
        {
            StageData level01 = AssetDatabase.LoadAssetAtPath<StageData>(Level01StagePath);
            RoundData opening = AssetDatabase.LoadAssetAtPath<RoundData>(Level01OpeningRoundPath);
            Assert.That(level01, Is.Not.Null);
            Assert.That(opening, Is.Not.Null);
            Assert.That(level01.RoundDatas[0], Is.SameAs(opening));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyStagePanelPrefabPath);
            UI_LobbyStagePanel panel = prefab.GetComponentInChildren<UI_LobbyStagePanel>(true);
            SerializedProperty stages = new SerializedObject(panel).FindProperty("m_StageDatas");
            bool listed = false;
            for (int i = 0; i < stages.arraySize; i++)
            {
                listed |= stages.GetArrayElementAtIndex(i).objectReferenceValue == level01;
            }

            Assert.That(listed, Is.True, "로비가 레벨 1 스테이지를 참조해야 합니다.");
        }

        /// <summary>실전 첫판은 연습판과 진영을 뒤집어, 색이 아니라 직업과 배치로 읽게 합니다.</summary>
        [Test]
        public void Level1OpeningFlipsThePracticeFormation()
        {
            RoundContext context = CreateContext(Level01StagePath);

            // 레드: 전열 1 + 후열 2, 블루: 전열 2 + 후열 1
            FirstPracticeFlowTests.AssertFormation(context.TeamADeployments, Team.Red, 1, 2);
            FirstPracticeFlowTests.AssertFormation(context.TeamBDeployments, Team.Blue, 2, 1);
        }

        /// <summary>레벨 데이터를 다시 생성해도 첫 대진이 지금 에셋과 같아야 합니다.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void FirstMatchAssetsFollowTheBuilderRule(bool practice)
        {
            RoundData asset = AssetDatabase.LoadAssetAtPath<RoundData>(practice ? PracticeRoundPath : Level01OpeningRoundPath);
            Assert.That(asset, Is.Not.Null);

            RoundData generated = ScriptableObject.CreateInstance<RoundData>();
            try
            {
                if (practice)
                {
                    StageLevelDesignBuilder.ApplyPracticeRoundRule(generated);
                }
                else
                {
                    StageLevelDesignBuilder.ApplyLevelRoundRule(generated, 1, 1);
                }

                AssertSameGrid(generated.TeamAGrid, asset.TeamAGrid, "레드");
                AssertSameGrid(generated.TeamBGrid, asset.TeamBGrid, "블루");
            }
            finally
            {
                Object.DestroyImmediate(generated);
            }
        }

        [Test]
        public void FormationLayoutMatchesTheCombatColumnJudgement()
        {
            foreach (Team team in new[] { Team.Red, Team.Blue })
            {
                for (int cell = 0; cell < FormationLayout.CellCount; cell++)
                {
                    FirstEliminatedColumnPrediction column = CombatPhase.GetColumnPrediction(team, cell);
                    bool combatFront = column == FirstEliminatedColumnPrediction.RedFront ||
                                       column == FirstEliminatedColumnPrediction.BlueFront;
                    Assert.That(FormationLayout.IsFrontCell(team, cell), Is.EqualTo(combatFront), $"{team} {cell}번 칸");
                    Assert.That(
                        FormationLayout.GetCellIndex(team, FormationLayout.GetRow(cell), combatFront),
                        Is.EqualTo(cell));
                }
            }
        }

        /// <summary>
        /// 전투 카메라는 +Z를 바라보므로 Z가 클수록 화면 위쪽입니다.
        /// 격자가 1행을 맨 위에 그리는 것과 같이, 전장에서도 1행이 가장 먼 줄이어야 합니다.
        /// </summary>
        [Test]
        public void BattleCellsFollowThePreviewGridOrientation()
        {
            foreach (Team team in new[] { Team.Red, Team.Blue })
            {
                for (int row = 0; row < FormationLayout.RowCount; row++)
                {
                    Vector3 left = CombatPhase.GetGridCellCenterPosition(team, row * FormationLayout.ColumnCount);
                    Vector3 right = CombatPhase.GetGridCellCenterPosition(team, row * FormationLayout.ColumnCount + 1);
                    Assert.That(left.x, Is.LessThan(right.x), $"{team} {row + 1}행의 왼쪽 열이 화면 왼쪽");
                    Assert.That(left.z, Is.EqualTo(right.z).Within(0.001f), $"{team} {row + 1}행은 같은 줄");

                    if (row == 0) continue;
                    Vector3 above = CombatPhase.GetGridCellCenterPosition(team, (row - 1) * FormationLayout.ColumnCount);
                    Assert.That(above.z, Is.GreaterThan(left.z), $"{team} {row}행이 {row + 1}행보다 화면 위쪽");
                }
            }

            for (int cell = 0; cell < FormationLayout.CellCount; cell++)
            {
                Vector3 red = CombatPhase.GetGridCellCenterPosition(Team.Red, cell);
                Vector3 blue = CombatPhase.GetGridCellCenterPosition(Team.Blue, cell);
                Assert.That(red.x, Is.LessThan(0f), "레드는 화면 왼쪽");
                Assert.That(blue.x, Is.GreaterThan(0f), "블루는 화면 오른쪽");

                // 앞줄은 상대와 마주 보는 쪽, 곧 전장 가운데에 더 가깝습니다.
                int row = FormationLayout.GetRow(cell);
                foreach (Team team in new[] { Team.Red, Team.Blue })
                {
                    float front = Mathf.Abs(CombatPhase.GetGridCellCenterPosition(team, FormationLayout.GetCellIndex(team, row, true)).x);
                    float back = Mathf.Abs(CombatPhase.GetGridCellCenterPosition(team, FormationLayout.GetCellIndex(team, row, false)).x);
                    Assert.That(front, Is.LessThan(back), $"{team} {row + 1}행 앞줄이 가운데에 더 가깝다");
                }
            }
        }

        /// <summary>배팅 화면의 진영 격자는 칸 번호 순서대로 왼쪽 위에서 가로로 채웁니다.</summary>
        [Test]
        public void PreviewGridFillsCellsRowByRowFromTheTopLeft()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BettingPrefabPath);
            Assert.That(prefab, Is.Not.Null);

            foreach (string groupName in new[] { "RedFaction_Group", "BlueFaction_Group" })
            {
                Transform group = FindChild(prefab.transform, groupName);
                Assert.That(group, Is.Not.Null, groupName);
                GridLayoutGroup grid = group.GetComponentInChildren<GridLayoutGroup>(true);
                Assert.That(grid, Is.Not.Null, groupName);
                Assert.That(grid.startCorner, Is.EqualTo(GridLayoutGroup.Corner.UpperLeft));
                Assert.That(grid.startAxis, Is.EqualTo(GridLayoutGroup.Axis.Horizontal));
                Assert.That(grid.constraint, Is.EqualTo(GridLayoutGroup.Constraint.FixedColumnCount));
                Assert.That(grid.constraintCount, Is.EqualTo(FormationLayout.ColumnCount));
                Assert.That(grid.transform.childCount, Is.EqualTo(FormationLayout.CellCount));
                for (int cell = 0; cell < FormationLayout.CellCount; cell++)
                {
                    // 배팅 페이즈는 UnitSlot_N을 N-1번 칸으로 연결합니다.
                    Assert.That(grid.transform.GetChild(cell).name, Is.EqualTo($"UnitSlot_{cell + 1}"));
                }
            }
        }

        /// <summary>전투는 배팅 화면이 보여준 편성을 다시 뽑지 않고, 같은 칸에 같은 유닛을 세웁니다.</summary>
        [TestCase(PracticeStagePath)]
        [TestCase(Level01StagePath)]
        public void BattleSpawnsTheUnitsAndCellsShownInThePreview(string stagePath)
        {
            RoundContext context = CreateContext(stagePath);
            var phaseObject = new GameObject("FirstMatchupCombatPhase");
            try
            {
                CombatPhase combat = phaseObject.AddComponent<CombatPhase>();
                combat.InitializePhase(context);
                var config = (BattleConfig)typeof(CombatPhase)
                    .GetMethod("BuildBattleConfig", PrivateInstance)
                    .Invoke(combat, null);
                SpawnPlan[] plans = config.SpawnPlans.ToArray();

                Assert.That(plans.Length, Is.EqualTo(context.TeamAUnitDatas.Count + context.TeamBUnitDatas.Count));
                Assert.That(plans.Length, Is.EqualTo(6), "첫 대진은 팀마다 세 명입니다.");

                foreach (SpawnPlan plan in plans)
                {
                    List<TeamUnitDeployment> deployments =
                        plan.Team == Team.Red ? context.TeamADeployments : context.TeamBDeployments;
                    TeamUnitDeployment shown = deployments.Find(item => item.CellIndex == plan.CellIndex);
                    Assert.That(shown, Is.Not.Null, $"{plan.Team} {plan.CellIndex}번 칸은 미리보기에 없던 칸입니다.");
                    Assert.That(shown.Units, Does.Contain(plan.UnitData));

                    // 같은 칸 안에서만 조금 흩어 세웁니다.
                    Vector3 center = CombatPhase.GetGridCellCenterPosition(plan.Team, plan.CellIndex);
                    Assert.That(plan.Position.x, Is.EqualTo(center.x).Within(0.31f));
                    Assert.That(plan.Position.z, Is.EqualTo(center.z).Within(0.31f));
                }
            }
            finally
            {
                Object.DestroyImmediate(phaseObject);
            }
        }

        private static RoundContext CreateContext(string stagePath)
        {
            StageData stage = AssetDatabase.LoadAssetAtPath<StageData>(stagePath);
            Assert.That(stage, Is.Not.Null, stagePath);
            var context = new RoundContext();
            context.InitializeStage(stage);
            context.SetRoundData(stage, 0);
            context.AssignUnitsForBetting();
            return context;
        }

        private static void AssertSameGrid(GridCellData[] expected, GridCellData[] actual, string teamLabel)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length), teamLabel);
            for (int cell = 0; cell < expected.Length; cell++)
            {
                string label = $"{teamLabel} {cell}번 칸";
                Assert.That(actual[cell].IsFixed, Is.EqualTo(expected[cell].IsFixed), label);
                Assert.That(actual[cell].SpawnProbability, Is.EqualTo(expected[cell].SpawnProbability), label);
                if (!expected[cell].IsFixed) continue;

                Assert.That(actual[cell].FixedUnit, Is.SameAs(expected[cell].FixedUnit), label);
                Assert.That(actual[cell].FixedCount, Is.EqualTo(expected[cell].FixedCount), label);
                Assert.That(actual[cell].IsValid(), Is.True, label);
            }
        }

        private static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChild(root.GetChild(i), name);
                if (found != null) return found;
            }

            return null;
        }
    }
}
#endif
