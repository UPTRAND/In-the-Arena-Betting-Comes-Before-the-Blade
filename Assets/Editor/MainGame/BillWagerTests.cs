#if UNITY_EDITOR && UNITY_6000_0_OR_NEWER
using System.Reflection;
using InTheArena.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.MainGame.Editor
{
    /// <summary>지폐 판돈 입력의 한도, 확정 한 번 차감, 잔액 미리보기와 정산의 일치를 검증합니다.</summary>
    public sealed class BillWagerTests
    {
        private const string BettingPrefabPath = "Assets/Prefabs/UI/Panel/UI_BettingPhase.prefab";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private StageData m_Stage;
        private RoundContext m_Context;
        private GameObject m_PhaseObject;
        private BettingPhase m_Phase;

        /// <summary>실제 저장 파일을 쓰지 않는 500 Col 보유 컨텍스트와 배팅 페이즈를 준비합니다.</summary>
        [SetUp]
        public void SetUp()
        {
            m_Stage = ScriptableObject.CreateInstance<StageData>();
            m_Context = new RoundContext();
            m_Context.InitializeStage(m_Stage);
            m_Context.SetRoundData(m_Stage, 6);
            m_Context.RestoreSpecialBetOrder(new[]
            {
                SpecialBetType.RemainingTime,
                SpecialBetType.OddEven,
                SpecialBetType.FirstEliminatedColumn,
                SpecialBetType.SurvivingRow
            });

            m_PhaseObject = new GameObject("BillWagerTestPhase");
            m_Phase = m_PhaseObject.AddComponent<BettingPhase>();
            m_Phase.InitializePhase(m_Context);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_PhaseObject);
            Object.DestroyImmediate(m_Stage);
        }

        [TestCase(0, 0)]
        [TestCase(99, 0)]
        [TestCase(100, 100)]
        [TestCase(550, 500)]
        public void MaximumWagerIsZeroBelowTheMinimumBill(int ownedCall, int expected)
        {
            Assert.That(BettingRules.GetMaximumWager(ownedCall), Is.EqualTo(expected));
        }

        /// <summary>지폐 추가 한도는 확정 검증이 받아 주는 금액과 한 치도 어긋나지 않아야 합니다.</summary>
        [Test]
        public void AddLimitMatchesTicketValidation()
        {
            foreach (int ownedCall in new[] { 0, 50, 99, 100, 150, 199, 200, 499, 500 })
            {
                for (int draft = 100; draft <= 600; draft += 100)
                {
                    int next = draft + BettingRules.WagerStepCall;
                    bool acceptedByValidation = BettingRules.IsValidWager(next) && next <= ownedCall;
                    Assert.That(BettingRules.CanAddWagerStep(ownedCall, draft), Is.EqualTo(acceptedByValidation),
                        $"owned {ownedCall}, draft {draft}");
                }
            }
        }

        [Test]
        public void RemoveStopsAtTheMinimumBill()
        {
            Assert.That(BettingRules.CanRemoveWagerStep(300), Is.True);
            Assert.That(BettingRules.CanRemoveWagerStep(200), Is.True);
            Assert.That(BettingRules.CanRemoveWagerStep(100), Is.False);
        }

        /// <summary>500 Col 보유·300 Col 초안에서 세 번 눌러도 초안은 500 Col에서 멈추고 잔액은 그대로입니다.</summary>
        [Test]
        public void ThreeQuickBillsStopAtOwnedColAndLeaveBalanceUntouched()
        {
            SetDraft(FactionPrediction.Blue, 300);

            bool first = m_Phase.TryAddWagerBill();
            bool second = m_Phase.TryAddWagerBill();
            bool third = m_Phase.TryAddWagerBill();

            Assert.That(new[] { first, second, third }, Is.EqualTo(new[] { true, true, false }));
            Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(500));
            Assert.That(m_Phase.CanAddWagerBill, Is.False);
            Assert.That(m_Context.CurrentCall, Is.EqualTo(500));
        }

        [Test]
        public void RemovingBillsNeverGoesBelowOneBill()
        {
            SetDraft(FactionPrediction.Blue, 200);

            Assert.That(m_Phase.TryRemoveWagerBill(), Is.True);
            Assert.That(m_Phase.TryRemoveWagerBill(), Is.False);
            Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(100));
            Assert.That(m_Phase.CanRemoveWagerBill, Is.False);
        }

        /// <summary>확정 버튼을 반복 입력해도 원금은 한 번만 빠지고, 확정한 뒤에는 금액을 고칠 수 없습니다.</summary>
        [Test]
        public void RepeatedConfirmDeductsOnceAndLocksTheWager()
        {
            SetDraft(FactionPrediction.Blue, 300);

            Confirm();
            Confirm();
            Confirm();

            Assert.That(m_Context.CurrentCall, Is.EqualTo(200));
            Assert.That(m_Context.BetTicket, Is.SameAs(m_Phase.DraftTicket));
            Assert.That(m_Phase.DraftTicket.IsPlaced, Is.True);
            Assert.That(m_Phase.CanEditWager, Is.False);
            Assert.That(m_Phase.TryAddWagerBill(), Is.False);
            Assert.That(m_Phase.TryRemoveWagerBill(), Is.False);
            Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(300));
        }

        /// <summary>300 Col 메인 배팅은 확정 직후 200 Col, 적중하면 600 Col을 받아 800 Col이 됩니다.</summary>
        [Test]
        public void MainBetPreviewMatchesConfirmAndSettlement()
        {
            SetDraft(FactionPrediction.Blue, 300);
            WagerPreview preview = WagerPreview.Create(m_Context.CurrentCall, m_Phase.DraftTicket, false, false);

            Assert.That(preview.RemainingCall, Is.EqualTo(200));
            Assert.That(preview.WinPayoutCall, Is.EqualTo(600));
            Assert.That(preview.BalanceIfWin, Is.EqualTo(800));
            Assert.That(preview.BalanceIfLoss, Is.EqualTo(200));

            Confirm();
            Assert.That(m_Context.CurrentCall, Is.EqualTo(preview.RemainingCall));

            BetSettlement settlement = BetSettlementService.Settle(
                m_Context.BetTicket, new CombatResultSnapshot(Team.Blue, 12f, 0, 2, null, null));
            m_Context.StageSession.ApplySettlement(settlement);

            Assert.That(settlement.PayoutCall, Is.EqualTo(preview.WinPayoutCall));
            Assert.That(m_Context.CurrentCall, Is.EqualTo(preview.BalanceIfWin));
        }

        [Test]
        public void LostMainBetKeepsOnlyTheRemainingBalance()
        {
            SetDraft(FactionPrediction.Blue, 300);
            WagerPreview preview = WagerPreview.Create(m_Context.CurrentCall, m_Phase.DraftTicket, false, false);
            Confirm();

            BetSettlement settlement = BetSettlementService.Settle(
                m_Context.BetTicket, new CombatResultSnapshot(Team.Red, 12f, 2, 0, null, null));
            m_Context.StageSession.ApplySettlement(settlement);

            Assert.That(settlement.PayoutCall, Is.Zero);
            Assert.That(m_Context.CurrentCall, Is.EqualTo(preview.BalanceIfLoss));
            Assert.That(m_Context.CurrentCall, Is.EqualTo(200));
        }

        /// <summary>서브 배팅을 더하면 미리보기 배당과 실제 정산이 같은 조건(모두 적중)으로 계산됩니다.</summary>
        [TestCase(Team.Blue, 3, true)]
        [TestCase(Team.Blue, 2, false)]
        public void SubBetPreviewMatchesSettlement(Team winner, int blueAlive, bool allMatched)
        {
            SetDraft(FactionPrediction.Blue, 300);
            m_Phase.DraftTicket.SetOddEven(OddEvenPrediction.Odd);
            WagerPreview preview = WagerPreview.Create(m_Context.CurrentCall, m_Phase.DraftTicket, false, false);

            Assert.That(preview.Multiplier, Is.EqualTo(4));
            Assert.That(preview.WinPayoutCall, Is.EqualTo(1200));
            Assert.That(preview.BalanceIfWin, Is.EqualTo(1400));

            Confirm();
            BetSettlement settlement = BetSettlementService.Settle(
                m_Context.BetTicket, new CombatResultSnapshot(winner, 12f, 0, blueAlive, null, null));
            m_Context.StageSession.ApplySettlement(settlement);

            Assert.That(settlement.IsWin, Is.EqualTo(allMatched));
            Assert.That(m_Context.CurrentCall,
                Is.EqualTo(allMatched ? preview.BalanceIfWin : preview.BalanceIfLoss));
        }

        /// <summary>추가 배팅권과 보험은 미리보기와 정산에 같은 금액으로 반영됩니다.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void ItemPreviewMatchesSettlement(bool win)
        {
            SetDraft(FactionPrediction.Blue, 300);
            Assert.That(m_Context.RoundItemUsage.TryMarkUsed(ItemType.AdditionalBetTicket), Is.True);
            Assert.That(m_Context.RoundItemUsage.TryMarkUsed(ItemType.Insurance), Is.True);
            WagerPreview preview = WagerPreview.Create(m_Context.CurrentCall, m_Phase.DraftTicket, true, true);

            Assert.That(preview.WinPayoutCall, Is.EqualTo(1600));
            Assert.That(preview.BalanceIfWin, Is.EqualTo(1800));
            Assert.That(preview.LossPayoutCall, Is.EqualTo(300));
            Assert.That(preview.BalanceIfLoss, Is.EqualTo(500));

            Confirm();
            BetSettlement settlement = BetSettlementService.Settle(
                m_Context.BetTicket,
                new CombatResultSnapshot(win ? Team.Blue : Team.Red, 12f, win ? 0 : 2, win ? 2 : 0, null, null));
            m_Context.StageSession.ApplySettlement(settlement);

            Assert.That(m_Context.CurrentCall, Is.EqualTo(win ? preview.BalanceIfWin : preview.BalanceIfLoss));
        }

        [Test]
        public void ConfirmLabelNamesTeamAndAmount()
        {
            Assert.That(BettingPhase.BuildConfirmLabel(FactionPrediction.Blue, 300), Is.EqualTo("블루에\n300 Col\n걸기"));
            Assert.That(BettingPhase.BuildConfirmLabel(FactionPrediction.Red, 1500), Is.EqualTo("레드에\n1,500 Col\n걸기"));
            Assert.That(BettingPhase.BuildConfirmLabel(FactionPrediction.Draw, 100), Is.EqualTo("무승부에\n100 Col\n걸기"));
            Assert.That(BettingPhase.BuildConfirmLabel(FactionPrediction.NotSelected, 300), Is.EqualTo("확인"));
        }

        [Test]
        public void WagerSummaryFollowsSettlementConditions()
        {
            var main = new WagerPreview(500, 300, 2, false, false);
            Assert.That(BettingPhase.BuildWagerSummary(FactionPrediction.Blue, 0, main, false, false, string.Empty),
                Is.EqualTo("맞히면 ×2 · 잔액 800 Col\n빗나가면 잔액 200 Col"));

            var withSub = new WagerPreview(500, 300, 4, false, false);
            Assert.That(BettingPhase.BuildWagerSummary(FactionPrediction.Blue, 1, withSub, false, false, string.Empty),
                Does.StartWith("모두 맞히면 ×4 · 잔액 1,400 Col"));

            var withItems = new WagerPreview(500, 300, 2, true, true);
            Assert.That(BettingPhase.BuildWagerSummary(FactionPrediction.Blue, 0, withItems, true, true, string.Empty),
                Is.EqualTo("맞히면 ×2(+500) · 잔액 1,800 Col\n빗나가도 잔액 500 Col (보험)"));

            var draw = new WagerPreview(500, 300, 3, false, false);
            Assert.That(BettingPhase.BuildWagerSummary(FactionPrediction.Draw, 0, draw, false, false,
                    BettingPhase.BuildGoalLine(false, 1, 3, 1500)),
                Is.EqualTo("무승부면 ×3 · 잔액 1,100 Col\n빗나가면 잔액 200 Col\n<size=80%>남은 경기 3 · 목표 1,500 Col</size>"));
        }

        [Test]
        public void GoalLineShowsRemainingMatchesOnlyInRealStages()
        {
            Assert.That(BettingPhase.BuildGoalLine(false, 1, 3, 1500), Is.EqualTo("남은 경기 3 · 목표 1,500 Col"));
            Assert.That(BettingPhase.BuildGoalLine(false, 2, 3, 1500), Is.EqualTo("남은 경기 2 · 목표 1,500 Col"));
            Assert.That(BettingPhase.BuildGoalLine(false, 3, 3, 1500), Is.EqualTo("마지막 경기 · 목표 1,500 Col"));
            Assert.That(BettingPhase.BuildGoalLine(true, 1, 1, 0), Is.Empty);
        }

        /// <summary>실제 프리팹의 지폐 버튼이 초안을 바꾸고, 한도와 확정 뒤 잠금을 버튼 상태로 보여줍니다.</summary>
        [Test]
        public void PrefabBillButtonsDriveTheDraftAndLockAtLimits()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BettingPrefabPath);
            try
            {
                UI_BettingPhase bettingUi = root.GetComponentInChildren<UI_BettingPhase>(true);
                Assert.That(bettingUi, Is.Not.Null);
                UI_BillWager view = bettingUi.BillWager;
                Assert.That(view, Is.Not.Null, "지폐 판돈 입력이 프리팹에 설치되어 있어야 합니다.");
                Assert.That(view.AddBillButton, Is.Not.Null);
                Assert.That(view.RemoveBillButton, Is.Not.Null);
                Assert.That(view.AttentionTarget, Is.Not.Null);
                Assert.That(view.AddBillButton.GetComponent<UI_HoldRepeatTrigger>(), Is.Not.Null);
                Assert.That(view.RemoveBillButton.GetComponent<UI_HoldRepeatTrigger>(), Is.Not.Null);

                Slider slider = root.GetComponentInChildren<Slider>(true);
                Assert.That(slider == null || !slider.gameObject.activeSelf, Is.True,
                    "지폐 입력과 슬라이더가 같은 판돈을 동시에 고치면 안 됩니다.");

                typeof(BettingPhase).GetField("m_BettingUi", PrivateInstance).SetValue(m_Phase, bettingUi);
                SetDraft(FactionPrediction.Blue, 300);
                Invoke("SubscribeEvents");
                Invoke("SubscribeEvents");
                Invoke("RefreshBetSummary");

                Assert.That(view.State.BillCount, Is.EqualTo(3));
                Assert.That(view.VisibleTableBillCount, Is.EqualTo(3));

                view.AddBillButton.onClick.Invoke();
                Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(400), "준비가 겹쳐 불려도 한 번 누르면 100만 오릅니다.");
                view.AddBillButton.onClick.Invoke();
                view.AddBillButton.onClick.Invoke();

                Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(500));
                Assert.That(m_Context.CurrentCall, Is.EqualTo(500));
                Assert.That(view.AddBillButton.interactable, Is.False);
                Assert.That(view.RemoveBillButton.interactable, Is.True);
                Assert.That(view.State.BillCount, Is.EqualTo(5));

                for (int i = 0; i < 6; i++) view.RemoveBillButton.onClick.Invoke();
                Assert.That(m_Phase.DraftTicket.WagerCall, Is.EqualTo(100));
                Assert.That(view.RemoveBillButton.interactable, Is.False);
                Assert.That(view.AddBillButton.interactable, Is.True);

                Confirm();
                Assert.That(m_Context.CurrentCall, Is.EqualTo(400));
                Assert.That(view.AddBillButton.interactable, Is.False);
                Assert.That(view.RemoveBillButton.interactable, Is.False);

                Invoke("UnsubscribeEvents");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>판돈 초안을 테스트 값으로 바꿉니다. 실제 라운드에서는 준비 단계가 100 Col 초안을 새로 만듭니다.</summary>
        private void SetDraft(FactionPrediction faction, int wagerCall)
        {
            var ticket = new RoundBetTicket();
            ticket.SetFaction(faction);
            ticket.SetWager(wagerCall);
            typeof(BettingPhase).GetField("m_DraftTicket", PrivateInstance).SetValue(m_Phase, ticket);
        }

        private void Confirm()
        {
            Invoke("OnConfirmBetClicked");
        }

        private void Invoke(string methodName)
        {
            typeof(BettingPhase).GetMethod(methodName, PrivateInstance).Invoke(m_Phase, null);
        }
    }
}
#endif
