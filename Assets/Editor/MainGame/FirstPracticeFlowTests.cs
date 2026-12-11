#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using InTheArena.Save;
using InTheArena.Tests.Editor;
using InTheArena.UI;
using InTheArena.Unit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InTheArena.MainGame.Editor
{
    /// <summary>첫 경기 무료 연습판의 데이터, 안내 문구, 대진 배치를 검증합니다.</summary>
    public sealed class FirstPracticeFlowTests
    {
        private const string PracticeStagePath = "Assets/ScriptableObject/Stage/Practice/StageData_Practice.asset";
        private const string Level01StagePath = "Assets/ScriptableObject/Stage/LevelDesign/StageData_Level01_RoyalKnights.asset";
        private const string LobbyStagePanelPrefabPath = "Assets/Prefabs/UI/Panel/UI_LobbyStagePanel.prefab";

        [Test]
        public void PracticeStageIsSingleFreeMatchWithPracticeCol()
        {
            StageData practice = AssetDatabase.LoadAssetAtPath<StageData>(PracticeStagePath);

            Assert.That(practice, Is.Not.Null);
            Assert.That(practice.IsPractice, Is.True);
            Assert.That(practice.TotalRounds, Is.EqualTo(1));
            Assert.That(practice.InitialCall, Is.EqualTo(500));
            Assert.That(practice.IsValid(), Is.True);
        }

        [Test]
        public void LevelStagesAreNotPractice()
        {
            StageData level01 = AssetDatabase.LoadAssetAtPath<StageData>(Level01StagePath);

            Assert.That(level01, Is.Not.Null);
            Assert.That(level01.IsPractice, Is.False);
            Assert.That(level01.InitialCall, Is.EqualTo(500));
            Assert.That(level01.TargetCall, Is.EqualTo(1500));
        }

        [Test]
        public void LobbyStagePanelPrefabReferencesPracticeStage()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyStagePanelPrefabPath);
            Assert.That(prefab, Is.Not.Null);
            UI_LobbyStagePanel panel = prefab.GetComponentInChildren<UI_LobbyStagePanel>(true);
            Assert.That(panel, Is.Not.Null);

            var so = new SerializedObject(panel);
            var practice = so.FindProperty("m_PracticeStageData").objectReferenceValue as StageData;

            Assert.That(practice, Is.Not.Null);
            Assert.That(practice.IsPractice, Is.True);
        }

        [Test]
        public void PracticeContextUsesPracticeColLabel()
        {
            StageData practice = AssetDatabase.LoadAssetAtPath<StageData>(PracticeStagePath);
            StageData level01 = AssetDatabase.LoadAssetAtPath<StageData>(Level01StagePath);

            var context = new RoundContext();
            context.InitializeStage(practice);
            Assert.That(context.IsPractice, Is.True);
            Assert.That(context.CallUnitLabel, Is.EqualTo("연습 Col"));
            Assert.That(context.CurrentCall, Is.EqualTo(500));

            context.Clear();
            context.InitializeStage(level01);
            Assert.That(context.IsPractice, Is.False);
            Assert.That(context.CallUnitLabel, Is.EqualTo("Col"));
        }

        [Test]
        public void PracticeIntroCopyShowsFreeSingleMatch()
        {
            StageData practice = AssetDatabase.LoadAssetAtPath<StageData>(PracticeStagePath);

            UI_StageIntro.GetStageCopy(practice, out string stage, out string rounds, out string target);

            Assert.That(stage, Is.EqualTo("무료 연습 경기"));
            Assert.That(rounds, Is.EqualTo("한 판 · 입장권 0장"));
            Assert.That(target, Is.EqualTo("연습 500 Col로 승부 예측"));
        }

        [Test]
        public void LobbyCopyShowsPracticeForNewPlayer()
        {
            Assert.That(UI_LobbyStagePanel.GetLevelCopy(null, true), Does.Contain("첫 경기 연습"));

            string button = UI_LobbyStagePanel.GetStartButtonCopy(1, true, false);
            Assert.That(button, Does.Contain("무료 연습 경기"));
            Assert.That(button, Does.Contain("입장권 0장"));
        }

        [Test]
        public void LobbyCopyShowsRealEntryCostAndGoal()
        {
            StageData level01 = AssetDatabase.LoadAssetAtPath<StageData>(Level01StagePath);

            Assert.That(UI_LobbyStagePanel.GetLevelCopy(level01, false), Does.Contain("3경기 안에 1,500 Col"));

            string button = UI_LobbyStagePanel.GetStartButtonCopy(1, false, false);
            Assert.That(button, Does.Contain("레벨 1 입장"));
            Assert.That(button, Does.Contain("입장권 1장"));

            Assert.That(UI_LobbyStagePanel.GetStartButtonCopy(1, false, true), Does.Contain("자유 이용권 적용"));
            Assert.That(UI_LobbyStagePanel.GetLevelCopy(null, false), Is.EqualTo("준비 중"));
        }

        [Test]
        public void PracticeEntryInfoShowsRealCostAndGoal()
        {
            StageData level01 = AssetDatabase.LoadAssetAtPath<StageData>(Level01StagePath);

            Assert.That(
                ResultPhase.BuildPracticeEntryInfo(level01, false),
                Is.EqualTo("연습 완료 · 실전 입장권 1장 · 3경기 안에 1,500 Col"));
            Assert.That(
                ResultPhase.BuildPracticeEntryInfo(level01, true),
                Is.EqualTo("연습 완료 · 실전 자유 이용권 적용 · 3경기 안에 1,500 Col"));
            Assert.That(ResultPhase.BuildPracticeEntryInfo(null, false), Is.Empty);
        }

        [Test]
        public void ResultCopyUsesRecordedCombatResultAndSettlement()
        {
            var combat = new CombatResultSnapshot(Team.Blue, 12f, 0, 2, null, null);
            var settlement = new BetSettlement(true, 300, 2, 600, null);

            Assert.That(UI_ResultPhase.FormatOutcome(combat), Is.EqualTo("블루 승리 · 생존 레드 0 / 블루 2"));
            Assert.That(UI_ResultPhase.FormatBalance(settlement, 800, "Col"), Is.EqualTo("지급 600 · 정산 후 800 Col"));
            Assert.That(UI_ResultPhase.FormatBalance(settlement, 800, "연습 Col"), Is.EqualTo("지급 600 · 정산 후 800 연습 Col"));

            var draw = new CombatResultSnapshot(Team.None, 0f, 1, 1, null, null);
            var lost = new BetSettlement(false, 300, 0, 0, new[] { "WinningTeam" });
            Assert.That(UI_ResultPhase.FormatOutcome(draw), Is.EqualTo("무승부 · 생존 레드 1 / 블루 1"));
            Assert.That(UI_ResultPhase.FormatBalance(lost, 200, null), Is.EqualTo("지급 0 · 정산 후 200 Col"));
        }

        /// <summary>
        /// '결과 보기'를 빠르게 두 번 눌러도 두 번째 입력이 방금 나타난 실전 입장이나 로비 복귀에 닿지 않습니다.
        /// </summary>
        [Test]
        public void PracticeResultIgnoresTapsRightAfterEntryChoiceAppears()
        {
            var repository = new FakeSaveRepository();
            SaveManager previous = SaveManager.Instance;
            SaveManager save = CreatePracticeSaveManager(repository, out GameObject saveObject);
            ResultPhase phase = CreatePracticeResultPhase(out GameObject phaseObject);
            try
            {
                InvokePrivate(phase, "OnContinueClicked");
                Assert.That(phase.IsPhaseCompleted, Is.False, "최종 금액을 공개하기 전에는 정산을 닫지 않습니다.");
                Assert.That(save.IsFirstPracticeRequired, Is.True);

                InvokePrivate(phase, "OnPayoutRevealCompleted");
                Assert.That(save.IsFirstPracticeRequired, Is.False);
                Assert.That(repository.SaveCallCount, Is.EqualTo(1));

                InvokePrivate(phase, "OnContinueClicked");
                InvokePrivate(phase, "OnContinueClicked");
                InvokePrivate(phase, "OnSecondaryClicked");
                Assert.That(phase.IsPhaseCompleted, Is.False, "입장 선택이 나타난 직후의 연타는 무시해야 합니다.");

                ExpireFooterGuard(phase);
                InvokePrivate(phase, "OnContinueClicked");
                Assert.That(phase.IsPhaseCompleted, Is.True);
                Assert.That(repository.SaveCallCount, Is.EqualTo(1), "완료 저장은 한 번만 합니다.");
            }
            finally
            {
                SetSaveManagerInstance(previous);
                Object.DestroyImmediate(phaseObject);
                Object.DestroyImmediate(saveObject);
            }
        }

        /// <summary>'저장 다시 시도'가 성공한 순간의 연타도 실전 입장으로 넘어가지 않습니다.</summary>
        [Test]
        public void PracticeResultRetryAfterSaveFailureDoesNotEnterOnSameTap()
        {
            var repository = new FakeSaveRepository { FailNextSave = true };
            SaveManager previous = SaveManager.Instance;
            SaveManager save = CreatePracticeSaveManager(repository, out GameObject saveObject);
            ResultPhase phase = CreatePracticeResultPhase(out GameObject phaseObject);
            try
            {
                InvokePrivate(phase, "OnPayoutRevealCompleted");
                Assert.That(save.IsFirstPracticeRequired, Is.True, "저장에 실패하면 연습 완료로 기록하지 않습니다.");

                InvokePrivate(phase, "OnContinueClicked");
                Assert.That(save.IsFirstPracticeRequired, Is.False, "같은 정산에서 다시 저장할 수 있어야 합니다.");
                Assert.That(phase.IsPhaseCompleted, Is.False);

                InvokePrivate(phase, "OnContinueClicked");
                Assert.That(phase.IsPhaseCompleted, Is.False, "재시도가 성공한 직후의 연타는 무시해야 합니다.");

                ExpireFooterGuard(phase);
                InvokePrivate(phase, "OnSecondaryClicked");
                Assert.That(phase.IsPhaseCompleted, Is.True);
            }
            finally
            {
                SetSaveManagerInstance(previous);
                Object.DestroyImmediate(phaseObject);
                Object.DestroyImmediate(saveObject);
            }
        }

        /// <summary>개편 이후 생성해 연습이 필요한 저장을 가진 테스트용 SaveManager를 만듭니다.</summary>
        private static SaveManager CreatePracticeSaveManager(FakeSaveRepository repository, out GameObject owner)
        {
            var state = new PlayerProgressState();
            state.SetHearts(SaveManager.MaxHearts);
            state.SetCreatedWithSchemaVersion(PlayerSaveValidator.CurrentSchemaVersion);

            SetSaveManagerInstance(null);
            owner = new GameObject("PracticeResultTestSaveManager");
            SaveManager save = owner.AddComponent<SaveManager>();
            save.InitializeForTests(repository, new FakeClock(), state);
            SetSaveManagerInstance(save);
            return save;
        }

        /// <summary>연습 스테이지의 정산을 막 시작한 결과 페이즈를 만듭니다.</summary>
        private static ResultPhase CreatePracticeResultPhase(out GameObject owner)
        {
            var context = new RoundContext();
            context.InitializeStage(AssetDatabase.LoadAssetAtPath<StageData>(PracticeStagePath));
            Assert.That(context.IsPractice, Is.True);

            owner = new GameObject("PracticeResultTestPhase");
            ResultPhase phase = owner.AddComponent<ResultPhase>();
            phase.InitializePhase(context);
            InvokePrivate(phase, "InitializeResult");
            return phase;
        }

        private static void SetSaveManagerInstance(SaveManager value)
        {
            PropertyInfo property = typeof(SaveManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
            Assert.That(property, Is.Not.Null);
            property.SetValue(null, value);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, null);
        }

        /// <summary>보호 시간이 지난 뒤의 입력을 흉내 내도록 버튼이 바뀐 시각을 과거로 돌립니다.</summary>
        private static void ExpireFooterGuard(ResultPhase phase)
        {
            FieldInfo field = typeof(ResultPhase).GetField("m_FooterChangedAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(phase, Time.unscaledTime - ResultPhase.FooterChangeGuardSeconds - 0.01f);
        }

        [Test]
        public void PracticeMatchupSetsThickFrontAgainstBackFire()
        {
            StageData practice = AssetDatabase.LoadAssetAtPath<StageData>(PracticeStagePath);
            var context = new RoundContext();
            context.InitializeStage(practice);
            context.SetRoundData(practice, 0);
            context.AssignUnitsForBetting();

            // 레드: 전열 2 + 후열 1, 블루: 전열 1 + 후열 2. 배팅 미리보기와 전투 배치가 같은 편성을 씁니다.
            AssertFormation(context.TeamADeployments, Team.Red, 2, 1);
            AssertFormation(context.TeamBDeployments, Team.Blue, 1, 2);
        }

        /// <summary>전투가 쓰는 전열·후열 판정으로 편성의 열별 유닛 수와 역할을 확인합니다.</summary>
        internal static void AssertFormation(
            IReadOnlyList<TeamUnitDeployment> deployments,
            Team team,
            int expectedFront,
            int expectedBack)
        {
            int front = 0;
            int back = 0;
            foreach (TeamUnitDeployment deployment in deployments)
            {
                FirstEliminatedColumnPrediction column = CombatPhase.GetColumnPrediction(team, deployment.CellIndex);
                bool isFront = column == FirstEliminatedColumnPrediction.RedFront ||
                               column == FirstEliminatedColumnPrediction.BlueFront;
                foreach (UnitData unit in deployment.Units)
                {
                    Assert.That(unit, Is.Not.Null);
                    if (isFront)
                    {
                        front++;
                        Assert.That(unit.name, Is.EqualTo("UnitData_Knight"), "전열은 기사로 읽혀야 합니다.");
                    }
                    else
                    {
                        back++;
                        Assert.That(unit.name, Is.EqualTo("UnitData_Archer"), "후열은 궁수로 읽혀야 합니다.");
                    }
                }
            }

            Assert.That(front, Is.EqualTo(expectedFront), $"{team} 전열 유닛 수");
            Assert.That(back, Is.EqualTo(expectedBack), $"{team} 후열 유닛 수");
        }
    }
}
#endif
