#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using InTheArena.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.MainGame.Editor
{
    public sealed class LobbyWorldOverlayTests
    {
        private readonly List<GameObject> m_Created = new List<GameObject>();
        private UI_LobbyNavigationBar m_Navigation;
        private LobbyUIFlowController m_Flow;

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Created.Count - 1; i >= 0; i--)
            {
                if (m_Created[i] != null)
                {
                    Object.DestroyImmediate(m_Created[i]);
                }
            }

            m_Created.Clear();
        }

        [TestCase(LobbyTab.Units)]
        [TestCase(LobbyTab.Social)]
        public void TabSwitch_HidesOnlyNpcBubblesAndRestoresThemOnStage(LobbyTab tab)
        {
            CreateFlow();
            UI_QuestLobbyHud hud = CreateHud();
            RectTransform bubbleRoot = GetField<RectTransform>(hud, "m_BubbleRoot");
            GameObject bubble = new GameObject("ClickableNpcBubble", typeof(RectTransform), typeof(Button));
            bubble.transform.SetParent(bubbleRoot, false);
            Assert.That(bubble.activeInHierarchy, Is.True);

            // 실제 Navigation 이벤트로 전환하여 표시뿐 아니라 말풍선 입력 대상도 제거합니다.
            m_Navigation.Select(tab);

            Assert.That(m_Flow.CurrentTab, Is.EqualTo(tab));
            Assert.That(m_Flow.IsWorldOverlayVisible, Is.False);
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.False);
            Assert.That(bubble.activeInHierarchy, Is.False);
            AssertHudButtonsRemainAvailable(hud);

            hud.Refresh();
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.False);

            m_Navigation.Select(LobbyTab.Stage);

            Assert.That(m_Flow.IsWorldOverlayVisible, Is.True);
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.True);
            Assert.That(bubble.activeInHierarchy, Is.True);
        }

        [Test]
        public void HudCreatedAfterTabSwitch_UsesCurrentVisibilityImmediately()
        {
            CreateFlow();
            m_Navigation.Select(LobbyTab.Units);

            UI_QuestLobbyHud hud = CreateHud();

            Assert.That(GetField<RectTransform>(hud, "m_BubbleRoot").gameObject.activeSelf, Is.False);
            AssertHudButtonsRemainAvailable(hud);

            m_Navigation.Select(LobbyTab.Stage);
            Assert.That(GetField<RectTransform>(hud, "m_BubbleRoot").gameObject.activeSelf, Is.True);
        }

        [Test]
        public void HudReopenedAfterTabSwitch_ResubscribesToCurrentState()
        {
            CreateFlow();
            UI_QuestLobbyHud hud = CreateHud();
            hud.Close();
            InvokePrivate(hud, "OnDisable");
            m_Navigation.Select(LobbyTab.Social);

            hud.Open();

            Assert.That(GetField<RectTransform>(hud, "m_BubbleRoot").gameObject.activeSelf, Is.False);
            AssertHudButtonsRemainAvailable(hud);

            m_Navigation.Select(LobbyTab.Stage);
            Assert.That(GetField<RectTransform>(hud, "m_BubbleRoot").gameObject.activeSelf, Is.True);
        }

        [Test]
        public void FlowDisabled_HidesBubblesUntilLobbyWorldIsAvailableAgain()
        {
            CreateFlow();
            UI_QuestLobbyHud hud = CreateHud();
            RectTransform bubbleRoot = GetField<RectTransform>(hud, "m_BubbleRoot");

            m_Flow.gameObject.SetActive(false);
            InvokePrivate(m_Flow, "OnDisable");

            Assert.That(bubbleRoot.gameObject.activeSelf, Is.False);
            AssertHudButtonsRemainAvailable(hud);

            m_Flow.gameObject.SetActive(true);
            InvokePrivate(m_Flow, "OnEnable");
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void HudCreatedBeforeFlow_BindsWhenFlowBecomesAvailable()
        {
            UI_QuestLobbyHud hud = CreateHud();
            RectTransform bubbleRoot = GetField<RectTransform>(hud, "m_BubbleRoot");
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.False);

            CreateFlow();
            InvokePrivate(hud, "Update");

            Assert.That(bubbleRoot.gameObject.activeSelf, Is.True);
            m_Navigation.Select(LobbyTab.Units);
            Assert.That(bubbleRoot.gameObject.activeSelf, Is.False);
        }

        /// <summary>실제 네비게이션과 Stage 프리팹으로 Flow의 초기화·이벤트 경로를 구성합니다.</summary>
        private void CreateFlow()
        {
            m_Navigation = CreatePrefab<UI_LobbyNavigationBar>(
                "Assets/Prefabs/UI/HUD/UI_LobbyNavigationBar.prefab");
            CreatePrefab<UI_LobbyStagePanel>("Assets/Prefabs/UI/Panel/UI_LobbyStagePanel.prefab");
            CreateObject("UI_LobbyUnitPanel").SetActive(false);
            CreateObject("UI_LobbySocialPanel").SetActive(false);
            m_Flow = CreateObject("LobbyWorldOverlayTests_Flow").AddComponent<LobbyUIFlowController>();
            InvokePrivate(m_Flow, "OnEnable");

            // EditMode는 런타임 활성화 콜백을 자동 호출하지 않으므로 생명주기를 직접 진행합니다.
            // Start의 프레임 대기도 직접 진행하여 실제 이벤트 구독 코드를 실행합니다.
            IEnumerator start = (IEnumerator)InvokePrivate(m_Flow, "Start");
            while (start.MoveNext())
            {
            }
        }

        /// <summary>런타임에서 사용하는 HUD 프리팹을 열어 직렬화된 버튼·말풍선 구성을 검증합니다.</summary>
        private UI_QuestLobbyHud CreateHud()
        {
            UI_QuestLobbyHud hud = CreatePrefab<UI_QuestLobbyHud>(
                "Assets/Resources/UI/Quest/UI_QuestLobbyHud.prefab");
            hud.Open();
            return hud;
        }

        private static void AssertHudButtonsRemainAvailable(UI_QuestLobbyHud hud)
        {
            Assert.That(hud.BIsOpened, Is.True);
            Assert.That(hud.HasControl, Is.False);
            Assert.That(GetField<Button>(hud, "m_QuestListButton").IsActive(), Is.True);
            Assert.That(GetField<Button>(hud, "m_MailboxButton").IsActive(), Is.True);
            Assert.That(GetField<Button>(hud, "m_QuestListButton").IsInteractable(), Is.True);
            Assert.That(GetField<Button>(hud, "m_MailboxButton").IsInteractable(), Is.True);
        }

        private T CreatePrefab<T>(string path) where T : Component
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            GameObject instance = Object.Instantiate(prefab);
            m_Created.Add(instance);
            T component = instance.GetComponent<T>();
            Assert.That(component, Is.Not.Null, path);
            return component;
        }

        private GameObject CreateObject(string name)
        {
            GameObject created = new GameObject(name);
            m_Created.Add(created);
            return created;
        }

        private static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return (T)field.GetValue(target);
        }

        private static object InvokePrivate(object target, string name)
        {
            MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(target, null);
        }
    }
}
#endif
