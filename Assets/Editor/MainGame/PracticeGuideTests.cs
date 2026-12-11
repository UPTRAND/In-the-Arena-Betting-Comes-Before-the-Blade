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
    /// <summary>무료 연습판 배팅 화면의 한 줄 안내가 단계와 편성에 맞게 나오는지 검증합니다.</summary>
    public sealed class PracticeGuideTests
    {
        private const string PracticeStagePath = "Assets/ScriptableObject/Stage/Practice/StageData_Practice.asset";
        private const string Level01StagePath = "Assets/ScriptableObject/Stage/LevelDesign/StageData_Level01_RoyalKnights.asset";
        private const string BettingPrefabPath = "Assets/Prefabs/UI/Panel/UI_BettingPhase.prefab";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject m_PhaseObject;
        private BettingPhase m_Phase;

        [SetUp]
        public void SetUp()
        {
            m_PhaseObject = new GameObject("PracticeGuideTestPhase");
            m_Phase = m_PhaseObject.AddComponent<BettingPhase>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_PhaseObject);
        }

        [Test]
        public void GuideWaitsOnFormationsThenAsksForATeam()
        {
            var guide = new PracticeBettingGuide();
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.CompareFormations));

            Assert.That(guide.Tick(PracticeBettingGuide.CompareReadSeconds - 0.1f), Is.False);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.CompareFormations));

            Assert.That(guide.Tick(0.2f), Is.True);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.PickTeam));
            Assert.That(guide.Tick(10f), Is.False, "이후에는 시간이 흘러도 단계가 바뀌지 않습니다.");
        }

        [Test]
        public void PickingATeamEarlySkipsTheWaitAndUnpickingReturnsToTheTeamLine()
        {
            var guide = new PracticeBettingGuide();

            Assert.That(guide.SetTeamPicked(true), Is.True);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.AdjustWager));

            Assert.That(guide.SetTeamPicked(false), Is.True);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.PickTeam), "이미 본 편성 안내로는 돌아가지 않습니다.");
        }

        [Test]
        public void WagerLineFollowsTheTeamAndEndsAtConfirm()
        {
            var guide = new PracticeBettingGuide();

            // 팀을 고르기 전에 지폐부터 눌러도 팀 선택 안내가 먼저입니다.
            Assert.That(guide.NotifyWagerAdjusted(), Is.False);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.CompareFormations));

            guide.SetTeamPicked(true);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.Confirm));

            Assert.That(guide.NotifyConfirmed(), Is.True);
            Assert.That(guide.CurrentStep, Is.EqualTo(PracticeGuideStep.None));
            Assert.That(guide.Tick(10f), Is.False);
        }

        [Test]
        public void FormationLineIsBuiltFromTheActualLineups()
        {
            RoundContext practice = CreateContext(PracticeStagePath);
            RoundContext level01 = CreateContext(Level01StagePath);

            Assert.That(
                PracticeBettingGuide.BuildText(
                    PracticeGuideStep.CompareFormations,
                    FormationSummary.Create(practice.TeamADeployments, Team.Red),
                    FormationSummary.Create(practice.TeamBDeployments, Team.Blue),
                    0),
                Is.EqualTo("▲ 레드는 앞줄 기사 2명, 블루는 뒷줄 궁수 2명이 강점입니다"));

            // 실전 첫판은 같은 편성을 진영만 바꿔 냅니다.
            Assert.That(
                PracticeBettingGuide.BuildFormationLine(
                    FormationSummary.Create(level01.TeamADeployments, Team.Red),
                    FormationSummary.Create(level01.TeamBDeployments, Team.Blue)),
                Is.EqualTo("레드는 뒷줄 궁수 2명, 블루는 앞줄 기사 2명이 강점입니다"));
        }

        [Test]
        public void FormationSummaryCountsLinesAndDropsTheNameWhenUnitsAreMixed()
        {
            RoundContext practice = CreateContext(PracticeStagePath);
            UnitData knight = practice.TeamADeployments.Find(item => item.CellIndex == 1).Units[0];
            UnitData archer = practice.TeamADeployments.Find(item => item.CellIndex == 2).Units[0];

            FormationSummary red = FormationSummary.Create(practice.TeamADeployments, Team.Red);
            Assert.That(red.FrontCount, Is.EqualTo(2));
            Assert.That(red.BackCount, Is.EqualTo(1));
            Assert.That(red.FrontUnit, Is.SameAs(knight));
            Assert.That(red.BackUnit, Is.SameAs(archer));

            var mixed = new List<TeamUnitDeployment>
            {
                new TeamUnitDeployment(FormationLayout.GetCellIndex(Team.Red, 0, true), new List<UnitData> { knight }),
                new TeamUnitDeployment(FormationLayout.GetCellIndex(Team.Red, 2, true), new List<UnitData> { archer }),
                new TeamUnitDeployment(FormationLayout.GetCellIndex(Team.Red, 1, false), new List<UnitData> { archer })
            };
            Assert.That(FormationSummary.Create(mixed, Team.Red).DescribeStrength(), Is.EqualTo("앞줄 2명"));

            var balanced = new List<TeamUnitDeployment>
            {
                new TeamUnitDeployment(FormationLayout.GetCellIndex(Team.Blue, 0, true), new List<UnitData> { knight }),
                new TeamUnitDeployment(FormationLayout.GetCellIndex(Team.Blue, 0, false), new List<UnitData> { archer })
            };
            FormationSummary even = FormationSummary.Create(balanced, Team.Blue);
            Assert.That(even.DescribeStrength(), Is.Null);
            Assert.That(
                PracticeBettingGuide.BuildFormationLine(red, even),
                Is.EqualTo("양 팀의 유닛과 배치를 비교해 보세요"));
        }

        [Test]
        public void LaterLinesNameTheNextActionAndTheirSlot()
        {
            FormationSummary none = default;

            Assert.That(
                PracticeBettingGuide.BuildText(PracticeGuideStep.PickTeam, none, none, 0),
                Is.EqualTo("▼ 이길 것 같은 팀을 골라 보세요"));
            Assert.That(
                PracticeBettingGuide.BuildText(PracticeGuideStep.AdjustWager, none, none, 2),
                Is.EqualTo("▼ 지폐를 눌러 판돈을 올려 보세요 · 맞히면 2배"));
            Assert.That(
                PracticeBettingGuide.BuildText(PracticeGuideStep.AdjustWager, none, none, 3),
                Does.EndWith("맞히면 3배"));
            Assert.That(
                PracticeBettingGuide.BuildText(PracticeGuideStep.Confirm, none, none, 2),
                Does.Contain("도장"));
            Assert.That(PracticeBettingGuide.BuildText(PracticeGuideStep.None, none, none, 2), Is.Empty);

            Assert.That(PracticeBettingGuide.UsesLowerSlot(PracticeGuideStep.CompareFormations), Is.False);
            Assert.That(PracticeBettingGuide.UsesLowerSlot(PracticeGuideStep.PickTeam), Is.False);
            Assert.That(PracticeBettingGuide.UsesLowerSlot(PracticeGuideStep.AdjustWager), Is.True);
            Assert.That(PracticeBettingGuide.UsesLowerSlot(PracticeGuideStep.Confirm), Is.True);
        }

        /// <summary>실제 프리팹의 안내 띠가 연습판에서 편성 비교 → 판돈 → 확정 순으로 바뀌고, 확정하면 사라집니다.</summary>
        [Test]
        public void PrefabGuideFollowsThePracticeBetAndHidesAfterConfirm()
        {
            RoundContext context = CreateContext(PracticeStagePath);
            m_Phase.InitializePhase(context);

            GameObject root = PrefabUtility.LoadPrefabContents(BettingPrefabPath);
            try
            {
                UI_BettingPhase bettingUi = root.GetComponentInChildren<UI_BettingPhase>(true);
                UI_PracticeGuide view = bettingUi.PracticeGuide;
                Assert.That(view, Is.Not.Null, "연습 안내 띠가 프리팹에 설치되어 있어야 합니다.");
                Assert.That(view.IsShown, Is.False, "실전 화면에 남지 않도록 꺼 둔 채로 저장합니다.");
                Assert.That(view.GetComponent<LayoutElement>().ignoreLayout, Is.True);
                Assert.That(view.GetComponent<Image>().raycastTarget, Is.False, "안내 띠가 아래 입력을 가리면 안 됩니다.");

                SetField("m_BettingUi", bettingUi);
                SetField("m_DraftTicket", CreateDraft());
                Invoke("ResetPracticeGuide");
                Invoke("RefreshPracticeGuide");

                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.CompareFormations));
                Assert.That(view.IsShown, Is.True);
                Assert.That(view.IsLowerSlot, Is.False);
                Assert.That(view.CurrentText, Is.EqualTo("▲ 레드는 앞줄 기사 2명, 블루는 뒷줄 궁수 2명이 강점입니다"));

                SetFaction(FactionPrediction.Blue);
                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.AdjustWager));
                Assert.That(view.IsLowerSlot, Is.True);
                Assert.That(view.CurrentText, Does.EndWith("맞히면 2배"));

                SetFaction(FactionPrediction.Draw);
                Assert.That(view.CurrentText, Does.EndWith("맞히면 3배"), "무승부는 3배로 안내합니다.");

                SetFaction(FactionPrediction.NotSelected);
                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.PickTeam));
                Assert.That(view.IsLowerSlot, Is.False);

                SetFaction(FactionPrediction.Blue);
                Assert.That(m_Phase.TryAddWagerBill(), Is.True);
                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.Confirm));
                Assert.That(view.CurrentText, Does.Contain("도장"));

                Invoke("OnConfirmBetClicked");
                Assert.That(context.CurrentCall, Is.EqualTo(300));
                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.None));
                Assert.That(view.IsShown, Is.False);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [Test]
        public void GuideStaysHiddenInARealStage()
        {
            RoundContext context = CreateContext(Level01StagePath);
            m_Phase.InitializePhase(context);

            GameObject root = PrefabUtility.LoadPrefabContents(BettingPrefabPath);
            try
            {
                UI_BettingPhase bettingUi = root.GetComponentInChildren<UI_BettingPhase>(true);
                UI_PracticeGuide view = bettingUi.PracticeGuide;
                Assert.That(view, Is.Not.Null);
                // 연습판 뒤에 같은 화면으로 실전에 들어온 상황입니다.
                view.Show("이전 연습 안내", false);

                SetField("m_BettingUi", bettingUi);
                SetField("m_DraftTicket", CreateDraft());
                Invoke("ResetPracticeGuide");
                Invoke("RefreshPracticeGuide");

                Assert.That(m_Phase.CurrentPracticeGuideStep, Is.EqualTo(PracticeGuideStep.None));
                Assert.That(view.IsShown, Is.False);

                SetFaction(FactionPrediction.Red);
                Assert.That(m_Phase.TryAddWagerBill(), Is.True);
                Assert.That(view.IsShown, Is.False);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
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

        private static RoundBetTicket CreateDraft()
        {
            var ticket = new RoundBetTicket();
            ticket.SetWager(BettingRules.WagerStepCall);
            return ticket;
        }

        private void SetFaction(FactionPrediction prediction)
        {
            typeof(BettingPhase).GetMethod("SetFaction", PrivateInstance).Invoke(m_Phase, new object[] { prediction });
        }

        private void SetField(string fieldName, object value)
        {
            typeof(BettingPhase).GetField(fieldName, PrivateInstance).SetValue(m_Phase, value);
        }

        private void Invoke(string methodName)
        {
            typeof(BettingPhase).GetMethod(methodName, PrivateInstance).Invoke(m_Phase, null);
        }
    }
}
#endif
