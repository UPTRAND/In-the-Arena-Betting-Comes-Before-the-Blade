#if UNITY_EDITOR && UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using System.Reflection;
using InTheArena.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using UnitType = InTheArena.Unit.Unit;

namespace InTheArena.MainGame.Editor
{
    /// <summary>
    /// 관전 중 신호(내 배팅 표시, 앞줄 붕괴)와 정산 화면이 실제 전투 사건·정산 기록과 일치하는지 검증합니다.
    /// </summary>
    public sealed class SpectatorSignalTests
    {
        private const string HudPrefabPath = "Assets/Prefabs/UI/HUD/UI_BattlePhaseHUD.prefab";
        private const string ResultPrefabPath = "Assets/Prefabs/UI/Panel/ResultPhaseUI.prefab";
        private const string SoundCatalogPath = "Assets/ScriptableObject/SoundCatalog.asset";
        private const string PracticeStagePath = "Assets/ScriptableObject/Stage/Practice/StageData_Practice.asset";
        private const string Level01StagePath = "Assets/ScriptableObject/Stage/LevelDesign/StageData_Level01_RoyalKnights.asset";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        // 셀 번호 = 행 * 2 + 열. 레드의 앞줄은 오른쪽 열, 블루의 앞줄은 왼쪽 열입니다.
        private const int RedFrontCell = 1;
        private const int RedSecondFrontCell = 3;
        private const int RedBackCell = 0;
        private const int BlueFrontCell = 0;
        private const int BlueSecondFrontCell = 2;
        private const int BlueBackCell = 1;

        private readonly List<Object> m_Created = new List<Object>();
        private float m_PreviousSpeed;

        [SetUp]
        public void SetUp()
        {
            m_PreviousSpeed = Time.timeScale;
            InTheArena.Unit.BattleSimulation.PrepareBattle();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Created.Count - 1; i >= 0; i--)
            {
                if (m_Created[i] != null) Object.DestroyImmediate(m_Created[i]);
            }

            m_Created.Clear();
            InTheArena.Unit.UnitRegistry.Clear();
            Time.timeScale = m_PreviousSpeed;
        }

        // ---------- 전투 사건: 앞줄 붕괴 ----------

        [Test]
        public void FrontLineCollapse_FiresWhenLastFrontUnitFallsAndBackRowStands()
        {
            CombatPhase phase = CreateCombat(out RoundContext context);
            List<Team> signals = Listen(phase);
            UnitType redFront = AddUnit(phase, context, Team.Red, RedFrontCell);
            AddUnit(phase, context, Team.Red, RedBackCell);
            UnitType blueFront = AddUnit(phase, context, Team.Blue, BlueFrontCell);
            AddUnit(phase, context, Team.Blue, BlueBackCell);

            // 유닛을 배치한 것만으로는 신호가 나지 않습니다.
            Assert.That(signals, Is.Empty);
            Assert.That(phase.CollapsedFrontLineTeam, Is.Null);

            blueFront.ApplyDamage(10000f);

            Assert.That(signals, Is.EqualTo(new[] { Team.Blue }));
            Assert.That(phase.CollapsedFrontLineTeam, Is.EqualTo(Team.Blue));

            // 같은 라운드에서 상대 앞줄이 뒤따라 무너져도 신호는 한 번뿐입니다.
            redFront.ApplyDamage(10000f);

            Assert.That(signals, Is.EqualTo(new[] { Team.Blue }));
            Assert.That(phase.CollapsedFrontLineTeam, Is.EqualTo(Team.Blue));
        }

        [Test]
        public void FrontLineCollapse_WaitsUntilTheWholeFrontRowIsDown()
        {
            CombatPhase phase = CreateCombat(out RoundContext context);
            List<Team> signals = Listen(phase);
            UnitType frontA = AddUnit(phase, context, Team.Red, RedFrontCell);
            UnitType frontB = AddUnit(phase, context, Team.Red, RedSecondFrontCell);
            AddUnit(phase, context, Team.Red, RedBackCell);
            AddUnit(phase, context, Team.Blue, BlueFrontCell);

            frontA.ApplyDamage(10000f);
            Assert.That(signals, Is.Empty, "앞줄에 한 명이 남아 있으면 아직 무너진 것이 아닙니다.");

            frontB.ApplyDamage(10000f);
            Assert.That(signals, Is.EqualTo(new[] { Team.Red }));
        }

        [Test]
        public void FrontLineCollapse_IgnoresBackRowDeaths()
        {
            CombatPhase phase = CreateCombat(out RoundContext context);
            List<Team> signals = Listen(phase);
            AddUnit(phase, context, Team.Blue, BlueFrontCell);
            UnitType blueBack = AddUnit(phase, context, Team.Blue, BlueBackCell);
            AddUnit(phase, context, Team.Red, RedFrontCell);

            blueBack.ApplyDamage(10000f);

            Assert.That(signals, Is.Empty);
            Assert.That(phase.CollapsedFrontLineTeam, Is.Null);
        }

        [Test]
        public void FrontLineCollapse_IsNotATeamWipe()
        {
            CombatPhase phase = CreateCombat(out RoundContext context);
            List<Team> signals = Listen(phase);
            UnitType blueFront = AddUnit(phase, context, Team.Blue, BlueFrontCell);
            UnitType blueSecondFront = AddUnit(phase, context, Team.Blue, BlueSecondFrontCell);
            AddUnit(phase, context, Team.Red, RedFrontCell);

            blueFront.ApplyDamage(10000f);
            blueSecondFront.ApplyDamage(10000f);

            // 뒷줄이 없는 팀이 전멸한 것은 승패 장면이지 앞줄 붕괴 장면이 아닙니다.
            Assert.That(signals, Is.Empty);
            Assert.That(phase.CollapsedFrontLineTeam, Is.Null);
        }

        [Test]
        public void FrontLineCollapse_IsForgottenWhenTheNextRoundStarts()
        {
            CombatPhase phase = CreateCombat(out RoundContext context);
            List<Team> signals = Listen(phase);
            UnitType blueFront = AddUnit(phase, context, Team.Blue, BlueFrontCell);
            AddUnit(phase, context, Team.Blue, BlueBackCell);
            AddUnit(phase, context, Team.Red, RedFrontCell);
            blueFront.ApplyDamage(10000f);
            Assert.That(phase.CollapsedFrontLineTeam, Is.EqualTo(Team.Blue));

            MethodInfo summoned = typeof(CombatPhase).GetMethod("OnUnitSummoned", Private);
            EventInfo summonedEvent = typeof(InTheArena.Unit.BattleSimulation).GetEvent("UnitSummoned");
            try
            {
                // 다음 라운드의 전투 준비가 이전 라운드의 기록을 지웁니다.
                typeof(CombatPhase).GetMethod("InitializeCombat", Private).Invoke(phase, null);
                Assert.That(phase.CollapsedFrontLineTeam, Is.Null);

                UnitType redFront = AddUnit(phase, context, Team.Red, RedFrontCell);
                AddUnit(phase, context, Team.Red, RedBackCell);
                AddUnit(phase, context, Team.Blue, BlueFrontCell);
                redFront.ApplyDamage(10000f);

                Assert.That(signals, Is.EqualTo(new[] { Team.Blue, Team.Red }));
            }
            finally
            {
                // 전투 준비가 건 정적 구독을 테스트가 끝나기 전에 걷어냅니다.
                summonedEvent.RemoveEventHandler(null, Delegate.CreateDelegate(summonedEvent.EventHandlerType, phase, summoned));
            }
        }

        // ---------- 전투 HUD: 내 배팅 표시와 신호 ----------

        [Test]
        public void HudPrefab_HasSpectatorSignalsInstalledHiddenAndClickThrough()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            UI_BattlePhaseHUD hud = prefab.GetComponent<UI_BattlePhaseHUD>();
            UI_SpectatorSignals view = prefab.GetComponentInChildren<UI_SpectatorSignals>(true);

            Assert.That(view, Is.Not.Null);
            var hudSerialized = new SerializedObject(hud);
            Assert.That(hudSerialized.FindProperty("m_SpectatorSignals").objectReferenceValue, Is.SameAs(view));
            // 같은 프리팹의 전투 아이템 팀 선택 연결은 그대로 남아 있어야 합니다.
            Assert.That(hudSerialized.FindProperty("m_CombatItemTeamSelectionController").objectReferenceValue, Is.Not.Null);

            var serialized = new SerializedObject(view);
            string[] references =
            {
                "m_BetBadge", "m_BetBadgeText", "m_RedGridTag", "m_BlueGridTag", "m_Signal", "m_SignalBackground",
                "m_SignalTitle", "m_SignalDetail", "m_SignalFloor", "m_RedBar", "m_BlueBar"
            };
            foreach (string reference in references)
            {
                Assert.That(serialized.FindProperty(reference).objectReferenceValue, Is.Not.Null, reference);
            }

            Assert.That(view.IsBetShown, Is.False);
            Assert.That(view.IsSignalShown, Is.False);
            Assert.That(view.IsRedGridTagShown, Is.False);
            Assert.That(view.IsBlueGridTagShown, Is.False);

            // 전장 위에 놓이므로 전투 아이템 조준 터치를 가로채면 안 됩니다.
            var badge = (RectTransform)serialized.FindProperty("m_BetBadge").objectReferenceValue;
            foreach (Graphic graphic in view.GetComponentsInChildren<Graphic>(true))
            {
                Assert.That(graphic.raycastTarget, Is.False, graphic.name);
            }

            foreach (Graphic graphic in badge.GetComponentsInChildren<Graphic>(true))
            {
                Assert.That(graphic.raycastTarget, Is.False, graphic.name);
            }
        }

        [Test]
        public void SoundCatalog_HasFrontLineBreakClip()
        {
            SoundCatalog catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(SoundCatalogPath);
            catalog.RebuildLookup();

            Assert.That(catalog.TryGetSfx(SfxIds.FrontLineBreak, out AudioClip clip), Is.True);
            Assert.That(clip, Is.Not.Null);
            // 장면 하나를 짚는 짧은 소리여야 다음 장면을 덮지 않습니다.
            Assert.That(clip.length, Is.LessThanOrEqualTo(1.2f));
        }

        [TestCase(FactionPrediction.Red, "▼ 내 배팅 · 레드 300 Col", -1)]
        [TestCase(FactionPrediction.Blue, "▼ 내 배팅 · 블루 300 Col", 1)]
        [TestCase(FactionPrediction.Draw, "내 배팅 · 무승부 300 Col", 0)]
        public void BetMarker_ShowsPlacedMainBetOnTheBattleHud(FactionPrediction faction, string expected, int side)
        {
            UI_BattlePhaseHUD hud = CreateHud();
            RoundContext context = CreateStageContext(Level01StagePath);
            context.BetTicket = PlaceBet(context, faction, 300);

            RefreshBetMarker(hud, context);

            UI_SpectatorSignals view = hud.SpectatorSignals;
            Assert.That(view.IsBetShown, Is.True);
            Assert.That(view.ShownBet, Is.EqualTo(faction));
            Assert.That(view.BetText, Is.EqualTo(expected));
            Assert.That(Math.Sign(view.BetBadgePosition.x), Is.EqualTo(side), "건 팀의 생존 막대 쪽에 표시합니다.");
            Assert.That(view.IsRedGridTagShown, Is.EqualTo(faction == FactionPrediction.Red));
            Assert.That(view.IsBlueGridTagShown, Is.EqualTo(faction == FactionPrediction.Blue));
        }

        [Test]
        public void BetMarker_UsesPracticeColLabelInThePracticeMatch()
        {
            UI_BattlePhaseHUD hud = CreateHud();
            RoundContext context = CreateStageContext(PracticeStagePath);
            context.BetTicket = PlaceBet(context, FactionPrediction.Blue, 200);

            RefreshBetMarker(hud, context);

            Assert.That(hud.SpectatorSignals.BetText, Is.EqualTo("▼ 내 배팅 · 블루 200 연습 Col"));
        }

        [Test]
        public void BetMarker_StaysHiddenUntilTheBetIsPlaced()
        {
            UI_BattlePhaseHUD hud = CreateHud();
            RoundContext context = CreateStageContext(Level01StagePath);
            var draft = new RoundBetTicket();
            draft.SetFaction(FactionPrediction.Red);
            draft.SetWager(100);
            context.BetTicket = draft;

            RefreshBetMarker(hud, context);
            Assert.That(hud.SpectatorSignals.IsBetShown, Is.False);

            context.BetTicket = null;
            RefreshBetMarker(hud, context);
            Assert.That(hud.SpectatorSignals.IsBetShown, Is.False);
        }

        [TestCase(Team.Blue, FactionPrediction.Blue, "블루 앞줄 붕괴!", "내가 건 팀의 뒷줄이 드러났습니다")]
        [TestCase(Team.Blue, FactionPrediction.Red, "블루 앞줄 붕괴!", "상대 팀의 뒷줄이 드러났습니다")]
        [TestCase(Team.Red, FactionPrediction.Red, "레드 앞줄 붕괴!", "내가 건 팀의 뒷줄이 드러났습니다")]
        [TestCase(Team.Red, FactionPrediction.Blue, "레드 앞줄 붕괴!", "상대 팀의 뒷줄이 드러났습니다")]
        [TestCase(Team.Red, FactionPrediction.Draw, "레드 앞줄 붕괴!", "뒷줄이 드러났습니다")]
        [TestCase(Team.Blue, FactionPrediction.NotSelected, "블루 앞줄 붕괴!", "뒷줄이 드러났습니다")]
        public void SignalCopy_NamesTheTeamAndRelatesItToMyBet(Team collapsed, FactionPrediction myBet, string title, string detail)
        {
            Assert.That(UI_SpectatorSignals.BuildCollapseTitle(collapsed), Is.EqualTo(title));
            Assert.That(UI_SpectatorSignals.BuildCollapseDetail(collapsed, myBet), Is.EqualTo(detail));
        }

        [Test]
        public void Hud_PlaysTheSignalOnceFromTheCombatEventAndClearsItForTheNextRound()
        {
            UI_BattlePhaseHUD hud = CreateHud();
            CombatPhase phase = CreateCombat(out RoundContext combatContext);
            UnitType redFront = AddUnit(phase, combatContext, Team.Red, RedFrontCell);
            AddUnit(phase, combatContext, Team.Red, RedBackCell);
            UnitType blueFront = AddUnit(phase, combatContext, Team.Blue, BlueFrontCell);
            AddUnit(phase, combatContext, Team.Blue, BlueBackCell);

            RoundContext context = CreateStageContext(Level01StagePath);
            context.BetTicket = PlaceBet(context, FactionPrediction.Blue, 300);
            try
            {
                hud.BindAndShow(phase, context, null);
                UI_SpectatorSignals view = hud.SpectatorSignals;

                // 전투 시작의 공용 상태 갱신만으로는 신호가 뜨지 않고, 내 배팅만 표시됩니다.
                Assert.That(view.IsSignalShown, Is.False);
                Assert.That(view.SignalPlayCount, Is.Zero);
                Assert.That(view.ShownBet, Is.EqualTo(FactionPrediction.Blue));

                blueFront.ApplyDamage(10000f);

                Assert.That(view.IsSignalShown, Is.True);
                Assert.That(view.SignalPlayCount, Is.EqualTo(1));
                Assert.That(view.SignalTitle, Is.EqualTo("블루 앞줄 붕괴!"));
                Assert.That(view.SignalDetail, Is.EqualTo("내가 건 팀의 뒷줄이 드러났습니다"));

                redFront.ApplyDamage(10000f);
                Assert.That(view.SignalPlayCount, Is.EqualTo(1), "한 라운드에 한 번만 울립니다.");
                Assert.That(view.IsBetShown, Is.True, "신호가 떠도 내 배팅 표시는 유지됩니다.");

                // 라운드가 끝나 HUD가 닫히면 신호와 배팅 표시가 함께 사라집니다.
                hud.UnbindAndHide();
                Assert.That(view.IsSignalShown, Is.False);
                Assert.That(view.IsBetShown, Is.False);

                // 다음 라운드는 새 배팅만 보여 주고, 이전 라운드의 신호를 되살리지 않습니다.
                RoundContext next = CreateStageContext(Level01StagePath);
                next.BetTicket = PlaceBet(next, FactionPrediction.Red, 100);
                hud.BindAndShow(phase, next, null);

                Assert.That(view.IsSignalShown, Is.False);
                Assert.That(view.SignalPlayCount, Is.EqualTo(1));
                Assert.That(view.BetText, Is.EqualTo("▼ 내 배팅 · 레드 100 Col"));
            }
            finally
            {
                hud.UnbindAndHide();
            }
        }

        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2340f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1440f, 1920f)]
        public void Layout_KeepsMarkerOffTheUnitsAndSignalAboveTheItemBar(float width, float height)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                var viewport = (RectTransform)root.transform;
                var hud = root.GetComponent<UI_BattlePhaseHUD>();
                viewport.sizeDelta = new Vector2(width, height);
                typeof(UI_BattlePhaseHUD).GetMethod("RefreshLowerHudLayout", Private).Invoke(hud, null);

                UI_SpectatorSignals view = hud.SpectatorSignals;
                var serialized = new SerializedObject(view);
                var badge = (RectTransform)serialized.FindProperty("m_BetBadge").objectReferenceValue;
                var signal = (RectTransform)serialized.FindProperty("m_Signal").objectReferenceValue;
                var floor = (RectTransform)serialized.FindProperty("m_SignalFloor").objectReferenceValue;
                var redBar = (RectTransform)serialized.FindProperty("m_RedBar").objectReferenceValue;
                var blueBar = (RectTransform)serialized.FindProperty("m_BlueBar").objectReferenceValue;
                RectTransform timer = FindRect(root.transform, "BattleTimer_Box");

                // 건 팀의 막대 위, 가운데 타이머 바깥, 화면 안쪽에 놓입니다. 막대 아래는 맨 윗줄 유닛의 자리입니다.
                view.ShowBet(FactionPrediction.Blue, 1500, "연습 Col");
                Rect blueBadge = RectIn(viewport, badge);
                Assert.That(blueBadge.yMin, Is.GreaterThanOrEqualTo(RectIn(viewport, blueBar).yMax));
                Assert.That(blueBadge.xMin, Is.GreaterThanOrEqualTo(RectIn(viewport, timer).xMax));
                Assert.That(blueBadge.xMax, Is.LessThanOrEqualTo(viewport.rect.xMax));

                view.ShowBet(FactionPrediction.Red, 1500, "연습 Col");
                Rect redBadge = RectIn(viewport, badge);
                Assert.That(redBadge.yMin, Is.GreaterThanOrEqualTo(RectIn(viewport, redBar).yMax));
                Assert.That(redBadge.xMax, Is.LessThanOrEqualTo(RectIn(viewport, timer).xMin));
                Assert.That(redBadge.xMin, Is.GreaterThanOrEqualTo(viewport.rect.xMin));

                // 무승부는 같은 줄의 가운데입니다. 타이머 아래로 내리면 맨 윗줄 유닛을 가립니다.
                view.ShowBet(FactionPrediction.Draw, 1500, "연습 Col");
                Rect drawBadge = RectIn(viewport, badge);
                Assert.That(drawBadge.center.x, Is.EqualTo(RectIn(viewport, timer).center.x).Within(0.5f));
                Assert.That(drawBadge.yMin, Is.GreaterThanOrEqualTo(RectIn(viewport, redBar).yMax));

                // 신호 띠는 아이템 바 바로 위, 팀 막대보다 아래에 놓여 전투와 조작부를 가리지 않습니다.
                view.PlayFrontLineCollapse(Team.Blue, FactionPrediction.Blue);
                Rect signalRect = RectIn(viewport, signal);
                Rect floorRect = RectIn(viewport, floor);
                Assert.That(view.IsSignalShown, Is.True);
                Assert.That(signalRect.yMin, Is.GreaterThanOrEqualTo(floorRect.yMax));
                Assert.That(signalRect.yMin - floorRect.yMax, Is.LessThan(40f), "아이템 바에서 멀어지면 유닛을 가립니다.");
                Assert.That(signalRect.yMax, Is.LessThan(RectIn(viewport, blueBar).yMin));
                Assert.That(signalRect.xMin, Is.GreaterThanOrEqualTo(viewport.rect.xMin));
                Assert.That(signalRect.xMax, Is.LessThanOrEqualTo(viewport.rect.xMax));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------- 정산 화면: 기록된 결과와 숫자 일치 ----------

        [TestCase(FactionPrediction.Blue, Team.Blue, 0, 2, true, "블루 승리 · 생존 레드 0 / 블루 2", TestName = "Settlement_Win")]
        [TestCase(FactionPrediction.Red, Team.Blue, 0, 2, false, "블루 승리 · 생존 레드 0 / 블루 2", TestName = "Settlement_Loss")]
        [TestCase(FactionPrediction.Draw, Team.None, 1, 1, true, "무승부 · 생존 레드 1 / 블루 1", TestName = "Settlement_DrawBetOnDraw")]
        [TestCase(FactionPrediction.Red, Team.None, 1, 1, false, "무승부 · 생존 레드 1 / 블루 1", TestName = "Settlement_TeamBetOnDraw")]
        [TestCase(FactionPrediction.Red, Team.Red, 3, 0, true, "레드 승리 · 생존 레드 3 / 블루 0", TestName = "Settlement_RedWin")]
        public void SettlementCard_ShowsTheRecordedResultAndSettlement(
            FactionPrediction bet,
            Team winner,
            int redAlive,
            int blueAlive,
            bool expectWin,
            string expectedOutcome)
        {
            // 라운드 매니저와 같은 순서로 배팅 확정 → 전투 결과 기록 → 정산 → 잔액 반영을 거칩니다.
            RoundContext context = CreateStageContext(PracticeStagePath);
            int callBeforeBet = context.CurrentCall;
            RoundBetTicket ticket = PlaceBet(context, bet, 300);
            context.BetTicket = ticket;
            context.CombatResult = new CombatResultSnapshot(winner, 12f, redAlive, blueAlive, null, null);
            context.Settlement = BetSettlementService.Settle(ticket, context.CombatResult);
            context.StageSession.ApplySettlement(context.Settlement);

            Assert.That(context.Settlement.IsWin, Is.EqualTo(expectWin));
            Assert.That(context.CurrentCall, Is.EqualTo(callBeforeBet - 300 + context.Settlement.PayoutCall));

            GameObject instance = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ResultPrefabPath)));
            UI_ResultPhase ui = instance.GetComponent<UI_ResultPhase>();
            ui.Configure(context.BetTicket, context.CombatResult, context.Settlement, context.CallUnitLabel, context.CurrentCall);
            ui.Refresh();
            ui.RevealFinalResultImmediately();

            string unit = context.CallUnitLabel;
            Assert.That(unit, Is.EqualTo("연습 Col"));
            Assert.That(ReadText(ui, "m_OutcomeText"), Is.EqualTo(expectedOutcome));
            Assert.That(ReadText(ui, "m_OutcomeText"), Is.EqualTo(UI_ResultPhase.FormatOutcome(context.CombatResult)));
            Assert.That(ReadText(ui, "m_BetText"), Is.EqualTo($"{ticket.WagerCall} {unit}"));
            // 정산 기록의 배수는 건 배당이고, 카드는 적용된 배당을 보여 줍니다. 빗나가면 ×0입니다.
            int shownOdds = context.Settlement.IsWin ? context.Settlement.Multiplier : 0;
            Assert.That(ReadText(ui, "m_OddsText"), Is.EqualTo($"×{shownOdds}"));
            Assert.That(ticket.WagerCall * shownOdds, Is.EqualTo(context.Settlement.PayoutCall), "판돈 × 배당 = 지급");
            Assert.That(ReadText(ui, "m_ResultText"), Is.EqualTo($"{context.Settlement.PayoutCall} {unit}"));
            Assert.That(
                ReadText(ui, "m_BalanceText"),
                Is.EqualTo($"지급 {context.Settlement.PayoutCall} · 정산 후 {context.CurrentCall} {unit}"));

            // 내 선택과 정오 표시도 정산 계층의 판정을 그대로 씁니다.
            string pick = bet switch
            {
                FactionPrediction.Red => "레드",
                FactionPrediction.Blue => "블루",
                _ => "무승부"
            };
            TMP_Text pickLabel = null;
            foreach (TMP_Text label in instance.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.text.StartsWith("필수 메인 베팅", StringComparison.Ordinal)) pickLabel = label;
            }

            Assert.That(pickLabel, Is.Not.Null);
            Assert.That(pickLabel.text, Is.EqualTo($"필수 메인 베팅 · {pick}"));
            Assert.That(ReadFirstEntryIsCorrect(ui), Is.EqualTo(context.Settlement.IsWin));
        }

        // ---------- 준비 ----------

        private T Track<T>(T target) where T : Object
        {
            m_Created.Add(target);
            return target;
        }

        private CombatPhase CreateCombat(out RoundContext context)
        {
            var phase = Track(new GameObject("SpectatorSignalCombat")).AddComponent<CombatPhase>();
            context = new RoundContext { CurrentRound = 1 };
            phase.InitializePhase(context);
            typeof(CombatPhase).GetField("m_RemainingCombatTime", Private).SetValue(phase, 30f);
            return phase;
        }

        private static List<Team> Listen(CombatPhase phase)
        {
            var signals = new List<Team>();
            phase.OnFrontLineCollapsed += signals.Add;
            return signals;
        }

        private UnitType AddUnit(CombatPhase phase, RoundContext context, Team team, int cellIndex)
        {
            var data = Track(ScriptableObject.CreateInstance<InTheArena.Unit.UnitData>());
            typeof(InTheArena.Unit.UnitData).GetField("m_BaseStat", Private).SetValue(data, InTheArena.Unit.UnitStat.Default);
            var root = Track(new GameObject("SpectatorSignalUnit"));
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<UnitType>();
            unit.Initialize(data, (int)team);
            (team == Team.Red ? context.TeamAUnits : context.TeamBUnits).Add(unit);
            typeof(CombatPhase).GetMethod("RegisterUnitSlot", Private).Invoke(phase, new object[] { unit, team, cellIndex });
            return unit;
        }

        private UI_BattlePhaseHUD CreateHud()
        {
            GameObject instance = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath)));
            return instance.GetComponent<UI_BattlePhaseHUD>();
        }

        private static RoundContext CreateStageContext(string stagePath)
        {
            StageData stage = AssetDatabase.LoadAssetAtPath<StageData>(stagePath);
            Assert.That(stage, Is.Not.Null, stagePath);
            var context = new RoundContext();
            context.InitializeStage(stage);
            context.SetRoundData(stage, 0);
            return context;
        }

        private static RoundBetTicket PlaceBet(RoundContext context, FactionPrediction faction, int wager)
        {
            var ticket = new RoundBetTicket();
            ticket.SetFaction(faction);
            ticket.SetWager(wager);
            Assert.That(context.StageSession.TryPlaceBet(ticket, context, out string error), Is.True, error);
            return ticket;
        }

        private static void RefreshBetMarker(UI_BattlePhaseHUD hud, RoundContext context)
        {
            typeof(UI_BattlePhaseHUD).GetField("m_RoundContext", Private).SetValue(hud, context);
            typeof(UI_BattlePhaseHUD).GetMethod("RefreshBetMarker", Private).Invoke(hud, null);
        }

        private static string ReadText(UI_ResultPhase ui, string fieldName)
        {
            var text = (TMP_Text)typeof(UI_ResultPhase).GetField(fieldName, Private).GetValue(ui);
            Assert.That(text, Is.Not.Null, fieldName);
            Assert.That(text.gameObject.activeSelf, Is.True, fieldName);
            return text.text;
        }

        private static bool ReadFirstEntryIsCorrect(UI_ResultPhase ui)
        {
            var entries = (System.Collections.IList)typeof(UI_ResultPhase).GetField("m_Entries", Private).GetValue(ui);
            Assert.That(entries.Count, Is.EqualTo(1));
            object entry = entries[0];
            return (bool)entry.GetType().GetField("IsCorrect").GetValue(entry);
        }

        private static RectTransform FindRect(Transform root, string name)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name == name) return rect;
            }

            Assert.Fail("Missing authored HUD element: " + name);
            return null;
        }

        /// <summary>대상 사각형을 뷰포트의 로컬 좌표로 옮깁니다.</summary>
        private static Rect RectIn(RectTransform viewport, RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min = viewport.InverseTransformPoint(corners[0]);
            Vector2 max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector2 point = viewport.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
#endif
