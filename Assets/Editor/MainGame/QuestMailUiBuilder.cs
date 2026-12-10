#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using InTheArena.Quests;
using InTheArena.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace InTheArena.MainGame.Editor
{
    /// <summary>
    /// 퀘스트 콘텐츠 에셋, 로비 진입 UI와 말풍선 프리팹을 생성합니다.
    /// </summary>
    public static class QuestMailUiBuilder
    {
        private const string QuestResourceFolder = "Assets/Resources/Quest";
        private const string UiResourceFolder = "Assets/Resources/UI/Quest";
        private const string FontPath = "Assets/Font/Galmuri9 SDF.asset";

        private static TMP_FontAsset s_Font;

        [MenuItem("Tools/In The Arena/Rebuild Quest and Mail System Assets")]
        /// <summary>
        /// 퀘스트 정의와 로비 HUD를 다시 생성합니다. 퀘스트·우편 팝업은 프리팹에서 편집합니다.
        /// </summary>
        public static void Rebuild()
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder(QuestResourceFolder);
            EnsureFolder("Assets/Resources/UI");
            EnsureFolder(UiResourceFolder);

            s_Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (s_Font == null)
            {
                s_Font = TMP_Settings.defaultFontAsset;
            }

            BuildQuestContentAssets();

            QuestSpeechBubbleView bubblePrefab = BuildSpeechBubblePrefab();
            BuildLobbyHud(bubblePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QuestMailUiBuilder] 퀘스트 정의, 로비 HUD, 말풍선 프리팹을 생성했습니다.");
        }

        /// <summary>일일 3종·긴급 2종 정의와 카탈로그 에셋을 생성합니다.</summary>
        private static void BuildQuestContentAssets()
        {
            List<QuestDefinition> daily = new List<QuestDefinition>();
            List<QuestDefinition> emergency = new List<QuestDefinition>();

            daily.Add(CreateOrUpdateDefinition(
                "daily_double_bet",
                QuestKind.Daily,
                "이중 배팅",
                "{parameter} 팀에 베팅하여 {target}회 적중",
                QuestObjectiveKind.DoubleBet,
                new[] { 3, 5, 7 },
                1800));
            daily.Add(CreateOrUpdateDefinition(
                "daily_big_bettor",
                QuestKind.Daily,
                "큰손 배팅",
                "확정 베팅액 {target} Col 누적",
                QuestObjectiveKind.BigBettor,
                new[] { 3000, 4000, 5000 },
                1800));
            daily.Add(CreateOrUpdateDefinition(
                "daily_precise_bet",
                QuestKind.Daily,
                "정밀 배팅",
                "{parameter} 베팅 {target}회 적중",
                QuestObjectiveKind.PreciseBet,
                new[] { 3, 5, 7 },
                1800));

            emergency.Add(CreateOrUpdateDefinition(
                "emergency_raise_stakes",
                QuestKind.Emergency,
                "판돈 올리기",
                "스테이지 {target}회 연속 클리어",
                QuestObjectiveKind.ConsecutiveStageClear,
                new[] { 3, 4, 5 },
                1800));
            emergency.Add(CreateOrUpdateDefinition(
                "emergency_wager",
                QuestKind.Emergency,
                "내기",
                "승리 정산 지급액 {target} Col 획득",
                QuestObjectiveKind.WinningPayout,
                new[] { 3500, 4500, 5500 },
                1800));

            string catalogPath = QuestResourceFolder + "/QuestCatalog.asset";
            QuestCatalog catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<QuestCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }

            catalog.ConfigureForEditor(daily, emergency);
            EditorUtility.SetDirty(catalog);
        }

        private static QuestDefinition CreateOrUpdateDefinition(
            string definitionId,
            QuestKind kind,
            string title,
            string description,
            QuestObjectiveKind objective,
            int[] targets,
            int durationSeconds)
        {
            string path = QuestResourceFolder + "/" + definitionId + ".asset";
            QuestDefinition definition = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<QuestDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            definition.ConfigureForEditor(
                definitionId,
                kind,
                title,
                description,
                objective,
                targets,
                durationSeconds);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        /// <summary>NPC 머리 위에 표시할 임시 말풍선 프리팹을 생성합니다.</summary>
        private static QuestSpeechBubbleView BuildSpeechBubblePrefab()
        {
            GameObject root = CreateUiObject("QuestSpeechBubble", null, typeof(Image), typeof(Button), typeof(QuestSpeechBubbleView));
            RectTransform rect = root.GetComponent<RectTransform>();
            SetFixed(rect, new Vector2(150f, 64f));

            Image background = root.GetComponent<Image>();
            background.color = new Color(0.20f, 0.52f, 0.84f, 0.96f);
            Button button = root.GetComponent<Button>();
            button.targetGraphic = background;

            TMP_Text label = CreateText("Label", rect, "퀘스트", 24f, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 8f, 8f, 5f, 5f);

            QuestSpeechBubbleView view = root.GetComponent<QuestSpeechBubbleView>();
            SetReference(view, "m_Button", button);
            SetReference(view, "m_Label", label);
            SetReference(view, "m_Background", background);

            return SavePrefab(root, UiResourceFolder + "/QuestSpeechBubble.prefab")
                .GetComponent<QuestSpeechBubbleView>();
        }

        /// <summary>로비 진입 버튼·배지·말풍선 루트를 포함한 HUD 프리팹을 생성합니다.</summary>
        private static void BuildLobbyHud(QuestSpeechBubbleView bubblePrefab)
        {
            GameObject root = CreateUiObject("UI_QuestLobbyHud", null, typeof(CanvasGroup), typeof(UI_QuestLobbyHud));
            RectTransform rootRect = root.GetComponent<RectTransform>();
            Stretch(rootRect, 0f, 0f, 0f, 0f);

            RectTransform bubbles = CreateUiObject("BubbleRoot", rootRect).GetComponent<RectTransform>();
            Stretch(bubbles, 0f, 0f, 0f, 0f);
            CanvasGroup bubbleGroup = bubbles.gameObject.AddComponent<CanvasGroup>();
            bubbleGroup.ignoreParentGroups = false;

            // LobbyHeader의 설정 버튼 중심선에 맞추고 설정 버튼 아래로 우편, 퀘스트 순서로 배치합니다.
            RectTransform toolbar = CreateUiObject("Toolbar", rootRect, typeof(Image)).GetComponent<RectTransform>();
            SetAnchored(toolbar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-111f, -286f), new Vector2(112f, 168f));
            Image toolbarImage = toolbar.gameObject.GetComponent<Image>();
            toolbarImage.color = Color.clear;
            toolbarImage.raycastTarget = false;

            Button mailbox = CreateButton("MailboxButton", toolbar, "우편", new Color(0.73f, 0.47f, 0.16f, 1f), out _);
            SetAnchored(mailbox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 45f), new Vector2(112f, 78f));
            TMP_Text mailBadge = CreateBadge("MailBadge", mailbox.transform as RectTransform);

            Button quests = CreateButton("QuestButton", toolbar, "퀘스트", new Color(0.20f, 0.52f, 0.84f, 1f), out _);
            SetAnchored(quests.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(112f, 78f));
            TMP_Text questBadge = CreateBadge("QuestBadge", quests.transform as RectTransform);

            UI_QuestLobbyHud hud = root.GetComponent<UI_QuestLobbyHud>();
            SetReference(hud, "m_QuestListButton", quests);
            SetReference(hud, "m_MailboxButton", mailbox);
            SetReference(hud, "m_QuestBadgeText", questBadge);
            SetReference(hud, "m_MailBadgeText", mailBadge);
            SetReference(hud, "m_BubbleRoot", bubbles);
            SetReference(hud, "m_BubblePrefab", bubblePrefab);
            SetControlSettings(hud, false);

            root.SetActive(false);
            SavePrefab(root, UiResourceFolder + "/UI_QuestLobbyHud.prefab");
        }

        /// <summary>임시 단색 이미지와 TMP 라벨을 가진 버튼을 만듭니다.</summary>
        private static Button CreateButton(string name, Transform parent, string label, Color color, out TMP_Text labelText)
        {
            GameObject gameObject = CreateUiObject(name, parent, typeof(Image), typeof(Button));
            Image image = gameObject.GetComponent<Image>();
            image.color = color;
            Button button = gameObject.GetComponent<Button>();
            button.targetGraphic = image;

            labelText = CreateText("Label", gameObject.transform as RectTransform, label, 24f, TextAlignmentOptions.Center);
            Stretch(labelText.rectTransform, 8f, 8f, 6f, 6f);
            return button;
        }

        /// <summary>버튼 위에 배치할 원형 수량 배지를 만듭니다.</summary>
        private static TMP_Text CreateBadge(string name, RectTransform parent)
        {
            RectTransform backgroundRect = CreateUiObject(name, parent, typeof(Image)).GetComponent<RectTransform>();
            Image background = backgroundRect.GetComponent<Image>();
            background.color = new Color(0.88f, 0.18f, 0.16f, 1f);
            SetAnchored(backgroundRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(34f, 34f));

            TMP_Text badgeText = CreateText("Value", backgroundRect, "0", 18f, TextAlignmentOptions.Center);
            Stretch(badgeText.rectTransform, 0f, 0f, 0f, 0f);
            return badgeText;
        }

        /// <summary>프로젝트 기본 폰트를 적용한 TMP 텍스트 오브젝트를 만듭니다.</summary>
        private static TMP_Text CreateText(string name, Transform parent, string value, float fontSize, TextAlignmentOptions alignment)
        {
            GameObject gameObject = CreateUiObject(name, parent, typeof(TextMeshProUGUI));
            TMP_Text text = gameObject.GetComponent<TMP_Text>();
            text.font = s_Font;
            text.fontSize = fontSize;
            text.text = value;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        /// <summary>RectTransform과 요청 컴포넌트를 가진 UI 오브젝트를 만듭니다.</summary>
        private static GameObject CreateUiObject(string name, Transform parent, params Type[] components)
        {
            List<Type> types = new List<Type> { typeof(RectTransform) };
            if (components != null)
            {
                types.AddRange(components);
            }

            GameObject gameObject = new GameObject(name, types.ToArray());
            if (parent != null)
            {
                gameObject.transform.SetParent(parent, false);
                gameObject.layer = parent.gameObject.layer;
            }
            return gameObject;
        }

        /// <summary>임시 계층을 지정 경로의 프리팹으로 저장하고 씬 오브젝트를 정리합니다.</summary>
        private static GameObject SavePrefab(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>UI_Base의 제어 스택 사용 여부를 직렬화 프로퍼티에 설정합니다.</summary>
        private static void SetControlSettings(UI_Base control, bool hasControl)
        {
            SerializedObject serialized = new SerializedObject(control);
            serialized.FindProperty("m_HasControl").boolValue = hasControl;
            serialized.FindProperty("m_CanCloseControlWithBackButton").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>프리팹 컴포넌트의 직렬화 참조를 이름으로 연결합니다.</summary>
        private static void SetReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"Serialized property was not found: {target.GetType().Name}.{propertyName}");
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Assets 아래의 중첩 폴더가 없으면 순서대로 생성합니다.</summary>
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrWhiteSpace(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        /// <summary>RectTransform을 부모에 늘리고 네 방향 여백을 설정합니다.</summary>
        private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>RectTransform의 앵커를 중앙에 두고 고정 크기를 설정합니다.</summary>
        private static void SetFixed(RectTransform rect, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>앵커, 위치와 크기를 명시적으로 설정합니다.</summary>
        private static void SetAnchored(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
#endif
