#if UNITY_EDITOR
using System.Collections.Generic;
using InTheArena.MainGame;
using InTheArena.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace InTheArena.MainGame.Editor
{
    /// <summary>
    /// Stage/Betting 리팩터링 UI를 기존 프리팹과 MainGame/Debug 씬에 재현 가능하게 반영합니다.
    /// </summary>
    public static class StageBettingUiBuilder
    {
        private const string BettingPrefabPath = "Assets/Prefabs/UI/Panel/BettingPhaseUI.prefab";
        private const string NewBettingPrefabPath = "Assets/Prefabs/UI/Panel/UI_BettingPhase.prefab";
        private const string ResultPrefabPath = "Assets/Prefabs/UI/Panel/UI_StageResultPanel.prefab";
        private const string BillWagerRowName = "BillWager_Row";
        private const string PracticeGuideName = "PracticeGuide_Strip";
        // MainContent 위쪽 가장자리 기준입니다. 연습판에서 비어 있는 메인 베팅 줄의 위와 아래입니다.
        private static readonly Vector2 PracticeGuideUpperPosition = new Vector2(0f, -704f);
        private static readonly Vector2 PracticeGuideLowerPosition = new Vector2(0f, -867f);
        private const string BattleHudPrefabPath = "Assets/Prefabs/UI/HUD/UI_BattlePhaseHUD.prefab";
        private const string SoundCatalogPath = "Assets/ScriptableObject/SoundCatalog.asset";
        private const string FrontLineBreakClipPath = "Assets/Resources/SFX/FrontLine_Break.wav";
        private const string SpectatorOverlayName = "Spectator_Overlay";
        private const string MyBetBadgeName = "MyBet_Badge";
        private const string FrontLineSignalName = "FrontLine_Signal";
        // HUD 위쪽 가장자리 기준의 기본 자리입니다. 재생할 때는 아이템 바 바로 위로 다시 맞춥니다.
        private static readonly Vector2 FrontLineSignalPosition = new Vector2(0f, -818f);
        private static readonly Color MyBetGold = new Color(1f, 0.86f, 0.35f, 1f);
        private const string BillSpriteSheetPath = "Assets/Sprites/UI/Icon/item_sheet_preview_1280x256.png";
        private const string BillSpriteName = "item_sheet_preview_1280x256_3";
        private const int BillTableSlotCount = 5;

        [MenuItem("Tools/In The Arena/Install Team Betting Controls")]
        public static void InstallTeamBettingControls()
        {
            foreach (string path in new[] { NewBettingPrefabPath, BettingPrefabPath, "Assets/Prefabs/UI/HUD/UI_BattlePhaseHUD.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (path == NewBettingPrefabPath) EnsureNewControls(root.transform);
                    UpdateTeamBettingLabels(root.transform);
                    if (path == NewBettingPrefabPath)
                    {
                        SetTeamDropdownOptions(root.transform, "FirstAnnihilated_Group", "미선택", "전열", "후열");
                        SetTeamDropdownOptions(root.transform, "SurvivingSlots_Group", "미선택", "1행", "2행", "3행");
                    }

                    UI_BattlePhaseHUD hud = root.GetComponent<UI_BattlePhaseHUD>();
                    if (hud != null)
                    {
                        var serialized = new SerializedObject(hud);
                        var picker = root.GetComponentInChildren<UI_CombatItemTeamSelectionController>(true) ??
                            UI_CombatItemTeamSelectionController.Create(root.transform);
                        if (picker != null)
                        {
                            foreach (Transform child in picker.GetComponentsInChildren<Transform>(true))
                                child.gameObject.layer = root.layer;
                            serialized.FindProperty("m_CombatItemTeamSelectionController").objectReferenceValue = picker;
                            serialized.ApplyModifiedPropertiesWithoutUndo();
                        }
                        EnsureSpectatorSignals(root.transform);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        private static void SetTeamDropdownOptions(Transform root, string groupName, params string[] labels)
        {
            TMP_Dropdown dropdown = FindDescendant(root, groupName)?.GetComponentInChildren<TMP_Dropdown>(true);
            if (dropdown == null) return;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(labels));
            dropdown.SetValueWithoutNotify(0);
        }

        private static void UpdateTeamBettingLabels(Transform root)
        {
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.text = text.text switch
                {
                    "승리할 팀" => "필수 메인 베팅",
                    "마지막 생존 행" or "베팅 팀의 생존 행" => "베팅 팀 생존 행",
                    "첫 전멸 열" or "베팅 팀의 첫 전멸 열" => "베팅 팀 첫 전멸 열",
                    "남은 인원 수" or "ODD / EVEN" or "베팅 팀 생존 수 홀짝" => "베팅 팀 생존 수",
                    _ => text.text
                };
                if (text.text.StartsWith("베팅 팀"))
                {
                    text.enableAutoSizing = true;
                    text.fontSizeMax = text.fontSize;
                    text.fontSizeMin = text.fontSize * 0.85f;
                }
            }
        }

        /// <summary>기존 결과 프리팹의 디자인을 유지하며 저장 복구 버튼을 연결합니다.</summary>
        /// <summary>
        /// 새 배팅 프리팹에 지폐 판돈 입력만 설치합니다. 다른 프리팹과 씬은 열거나 저장하지 않습니다.
        /// 이미 설치되어 있으면 배치를 그대로 두고 참조만 다시 연결합니다.
        /// </summary>
        [MenuItem("Tools/In The Arena/Install Bill Wager Controls")]
        public static void InstallBillWagerControls()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(NewBettingPrefabPath);
            try
            {
                UI_BillWager view = EnsureBillWagerControls(root.transform);
                if (view == null)
                {
                    Debug.LogError("[StageBettingUiBuilder] BetAmount_Group was not found; bill wager controls were not installed.");
                    return;
                }

                PrefabUtility.SaveAsPrefabAsset(root, NewBettingPrefabPath);
                Debug.Log("[StageBettingUiBuilder] Bill wager controls installed.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// 판돈 영역에 지폐 지갑·배팅표·-100 버튼을 만들고 UI_BettingPhase에 연결합니다.
        /// 같은 금액을 고치던 슬라이더는 지우지 않고 꺼 둡니다.
        /// </summary>
        private static UI_BillWager EnsureBillWagerControls(Transform root)
        {
            Transform group = FindDescendant(root, "BetAmount_Group");
            if (group == null) return null;

            Transform row = group.Find(BillWagerRowName);
            if (row == null)
            {
                row = BuildBillWagerRow(root, group);
            }

            UI_BillWager view = row.GetComponent<UI_BillWager>();
            if (view == null) view = row.gameObject.AddComponent<UI_BillWager>();
            BindBillWagerView(view, row);

            Transform slider = group.Find("Betting_Slider");
            if (slider != null && slider.gameObject.activeSelf) slider.gameObject.SetActive(false);

            UI_BettingPhase bettingUi = root.GetComponentInChildren<UI_BettingPhase>(true);
            if (bettingUi != null)
            {
                var serialized = new SerializedObject(bettingUi);
                SetObject(serialized, "m_BillWager", view);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            ConfigureWagerSummaryTexts(root);
            return view;
        }

        private static Transform BuildBillWagerRow(Transform root, Transform group)
        {
            int layer = root.gameObject.layer;
            Transform nowColBox = group.Find("NowCol_Box");
            Image boxSource = nowColBox != null ? nowColBox.GetComponent<Image>() : null;
            TMP_Text valueSource = nowColBox != null ? nowColBox.Find("Col_Text")?.GetComponent<TMP_Text>() : null;
            TMP_Text labelSource = nowColBox != null ? nowColBox.Find("NowCol_Text")?.GetComponent<TMP_Text>() : null;
            Sprite billSprite = ResolveBillSprite(root);

            // 슬라이더가 있던 자리에 놓습니다. 왼쪽은 '남는 자본' 아래 지갑, 오른쪽은 '배팅액' 아래 배팅표입니다.
            RectTransform row = CreateCenteredRect(BillWagerRowName, group, new Vector2(0f, -140f), new Vector2(700f, 84f), layer);
            Transform slider = group.Find("Betting_Slider");
            if (slider != null) row.SetSiblingIndex(slider.GetSiblingIndex() + 1);

            RectTransform addButton = CreateBoxButton("AddBill_Button", row, new Vector2(-190f, 0f), new Vector2(316f, 80f), boxSource, layer);
            RectTransform walletBill = CreateBillImage("WalletBill_Image", addButton, new Vector2(-92f, 0f), 92f, billSprite, layer);
            walletBill.GetComponent<Image>().enabled = true;
            CreateWagerText("AddBill_Text", addButton, valueSource, "+100 Col", new Vector2(46f, 0f), new Vector2(190f, 60f), 34f, false, layer);

            RectTransform table = CreateCenteredRect("BetTable", row, new Vector2(95f, 0f), new Vector2(130f, 84f), layer);
            for (int i = 0; i < BillTableSlotCount; i++)
            {
                // 아래 지폐가 조금씩 보이도록 오른쪽 위로 어긋나게 쌓습니다.
                CreateBillImage($"TableBill_{i + 1}", table, new Vector2(-24f + i * 12f, -6f + i * 3f), 100f, billSprite, layer);
            }

            TMP_Text countText = CreateWagerText("TableCount_Text", row, labelSource, "×1", new Vector2(196f, 0f), new Vector2(72f, 60f), 40f, true, layer);
            countText.fontSizeMin = 22f;

            RectTransform removeButton = CreateBoxButton("RemoveBill_Button", row, new Vector2(290f, 0f), new Vector2(116f, 70f), boxSource, layer);
            TMP_Text removeLabel = CreateWagerText("RemoveBill_Text", removeButton, valueSource, "-100 Col", Vector2.zero, new Vector2(104f, 56f), 28f, true, layer);
            removeLabel.fontSizeMin = 16f;

            RectTransform flyLayer = CreateCenteredRect("BillFly_Layer", row, Vector2.zero, Vector2.zero, layer);
            Stretch(flyLayer);
            return row;
        }

        private static void BindBillWagerView(UI_BillWager view, Transform row)
        {
            var serialized = new SerializedObject(view);
            Transform addButton = row.Find("AddBill_Button");
            Transform removeButton = row.Find("RemoveBill_Button");
            SetObject(serialized, "m_AddBillButton", addButton != null ? addButton.GetComponent<Button>() : null);
            SetObject(serialized, "m_RemoveBillButton", removeButton != null ? removeButton.GetComponent<Button>() : null);
            SetObject(serialized, "m_AddBillLabel", addButton != null ? addButton.Find("AddBill_Text")?.GetComponent<TMP_Text>() : null);
            SetObject(serialized, "m_RemoveBillLabel", removeButton != null ? removeButton.Find("RemoveBill_Text")?.GetComponent<TMP_Text>() : null);
            SetObject(serialized, "m_WalletBill", addButton != null ? addButton.Find("WalletBill_Image") as RectTransform : null);
            SetObject(serialized, "m_TableCountText", row.Find("TableCount_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_FlyLayer", row.Find("BillFly_Layer") as RectTransform);

            Transform table = row.Find("BetTable");
            var bills = new List<Image>();
            if (table != null)
            {
                foreach (Transform child in table)
                {
                    Image bill = child.GetComponent<Image>();
                    if (bill != null) bills.Add(bill);
                }
            }

            SerializedProperty billArray = serialized.FindProperty("m_TableBills");
            billArray.arraySize = bills.Count;
            for (int i = 0; i < bills.Count; i++)
            {
                billArray.GetArrayElementAtIndex(i).objectReferenceValue = bills[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 확정 도장과 그 왼쪽 안내 문구가 팀·금액과 잔액 미리보기를 담을 수 있게 맞춥니다.
        /// 한 번 맞춘 뒤에는 다시 건드리지 않아 손으로 고친 배치를 보존합니다.
        /// </summary>
        private static void ConfigureWagerSummaryTexts(Transform root)
        {
            Transform stamp = FindDescendant(root, "ConfirmStamp_Group");
            TMP_Text stampText = stamp != null ? FindDescendant(stamp, "Multiplier_Text")?.GetComponent<TMP_Text>() : null;
            if (stampText != null && !stampText.enableAutoSizing)
            {
                // "블루에 / 300 Col / 걸기" 세 줄이 도장 테두리 장식 안쪽에 들어오도록 줄입니다.
                stampText.fontSizeMax = stampText.fontSize;
                stampText.fontSizeMin = 20f;
                stampText.enableAutoSizing = true;
                stampText.textWrappingMode = TextWrappingModes.NoWrap;
                stampText.overflowMode = TextOverflowModes.Overflow;
                stampText.margin = new Vector4(48f, 18f, 48f, 18f);
                stampText.raycastTarget = false;
            }

            TMP_Text agreeText = FindDescendant(root, "Agree_Text")?.GetComponent<TMP_Text>();
            if (agreeText != null && !agreeText.enableAutoSizing)
            {
                // 미리보기 세 줄을 담도록 위쪽 가장자리는 그대로 두고 아래로만 늘립니다.
                const float summaryHeight = 130f;
                RectTransform rect = agreeText.rectTransform;
                float top = rect.anchoredPosition.y + (1f - rect.pivot.y) * rect.sizeDelta.y;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, summaryHeight);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, top - (1f - rect.pivot.y) * summaryHeight);
                // 가장 긴 줄("맞히면 ×2 · 잔액 1,800 Col")이 한 줄에 들어오는 크기를 상한으로 둡니다.
                agreeText.fontSizeMax = Mathf.Min(agreeText.fontSize, 30f);
                agreeText.fontSizeMin = 22f;
                agreeText.enableAutoSizing = true;
                agreeText.alignment = TextAlignmentOptions.TopLeft;
                agreeText.raycastTarget = false;
            }
        }

        /// <summary>
        /// 새 배팅 프리팹에 무료 연습판의 한 줄 안내 띠만 설치합니다. 다른 프리팹과 씬은 열거나 저장하지 않습니다.
        /// 이미 설치되어 있으면 배치를 그대로 두고 참조만 다시 연결합니다.
        /// </summary>
        [MenuItem("Tools/In The Arena/Install Practice Guide")]
        public static void InstallPracticeGuide()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(NewBettingPrefabPath);
            try
            {
                UI_PracticeGuide view = EnsurePracticeGuide(root.transform);
                if (view == null)
                {
                    Debug.LogError("[StageBettingUiBuilder] MainContent was not found; the practice guide was not installed.");
                    return;
                }

                PrefabUtility.SaveAsPrefabAsset(root, NewBettingPrefabPath);
                Debug.Log("[StageBettingUiBuilder] Practice guide installed.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// 배팅 패널에 연습판 안내 띠를 만들고 UI_BettingPhase에 연결합니다.
        /// 띠는 꺼 둔 채로 저장하며, 연습판에서만 BettingPhase가 켭니다.
        /// </summary>
        private static UI_PracticeGuide EnsurePracticeGuide(Transform root)
        {
            Transform content = FindDescendant(root, "MainContent");
            if (content == null) return null;

            Transform strip = content.Find(PracticeGuideName);
            bool created = strip == null;
            if (created)
            {
                strip = BuildPracticeGuideStrip(root, content);
            }

            UI_PracticeGuide view = strip.GetComponent<UI_PracticeGuide>();
            if (view == null) view = strip.gameObject.AddComponent<UI_PracticeGuide>();

            var serialized = new SerializedObject(view);
            SetObject(serialized, "m_Text", strip.Find("Guide_Text")?.GetComponent<TMP_Text>());
            if (created)
            {
                // 연습판은 서브 배팅이 없어 메인 베팅 줄 위아래가 비어 있습니다. 그 두 빈칸을 안내 자리로 씁니다.
                serialized.FindProperty("m_UpperPosition").vector2Value = PracticeGuideUpperPosition;
                serialized.FindProperty("m_LowerPosition").vector2Value = PracticeGuideLowerPosition;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            UI_BettingPhase bettingUi = root.GetComponentInChildren<UI_BettingPhase>(true);
            if (bettingUi != null)
            {
                var bettingSerialized = new SerializedObject(bettingUi);
                SetObject(bettingSerialized, "m_PracticeGuide", view);
                bettingSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return view;
        }

        private static Transform BuildPracticeGuideStrip(Transform root, Transform content)
        {
            int layer = root.gameObject.layer;
            Transform nowColBox = FindDescendant(root, "NowCol_Box");
            Image boxSource = nowColBox != null ? nowColBox.GetComponent<Image>() : null;
            TMP_Text valueSource = nowColBox != null ? nowColBox.Find("Col_Text")?.GetComponent<TMP_Text>() : null;

            // MainContent 위쪽 가장자리를 기준으로 놓고, 세로 레이아웃에는 끼지 않게 합니다.
            RectTransform strip = CreateCenteredRect(PracticeGuideName, content, PracticeGuideUpperPosition, new Vector2(780f, 64f), layer);
            strip.anchorMin = new Vector2(0.5f, 1f);
            strip.anchorMax = new Vector2(0.5f, 1f);
            strip.anchoredPosition = PracticeGuideUpperPosition;
            strip.SetAsLastSibling();
            strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            Image background = strip.gameObject.AddComponent<Image>();
            if (boxSource != null)
            {
                background.sprite = boxSource.sprite;
                background.type = boxSource.type;
                background.color = boxSource.color;
                background.material = boxSource.material;
            }
            else
            {
                background.color = new Color(0.2f, 0.16f, 0.1f, 0.88f);
            }
            // 안내 띠가 아래에 있는 입력을 가리지 않게 합니다.
            background.raycastTarget = false;

            // 가장 긴 편성 비교 줄이 줄어들지 않고 들어가는 크기를 상한으로 두어 모든 줄이 같은 크기로 보이게 합니다.
            TMP_Text text = CreateWagerText("Guide_Text", strip, valueSource, string.Empty, Vector2.zero, new Vector2(740f, 52f), 26f, true, layer);
            text.fontSizeMin = 20f;
            text.color = new Color(1f, 0.93f, 0.62f, 1f);

            strip.gameObject.SetActive(false);
            return strip;
        }

        /// <summary>
        /// 전투 HUD 프리팹에 내 배팅 표시와 앞줄 붕괴 신호만 설치하고, 신호음을 사운드 카탈로그에 등록합니다.
        /// 다른 프리팹과 씬은 열거나 저장하지 않습니다. 이미 설치되어 있으면 배치를 그대로 두고 참조만 다시 연결합니다.
        /// </summary>
        [MenuItem("Tools/In The Arena/Install Spectator Signals")]
        public static void InstallSpectatorSignals()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BattleHudPrefabPath);
            try
            {
                UI_SpectatorSignals view = EnsureSpectatorSignals(root.transform);
                if (view == null)
                {
                    Debug.LogError("[StageBettingUiBuilder] StatusBar was not found; the spectator signals were not installed.");
                    return;
                }

                PrefabUtility.SaveAsPrefabAsset(root, BattleHudPrefabPath);
                Debug.Log("[StageBettingUiBuilder] Spectator signals installed.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            EnsureSfxEntry(SfxIds.FrontLineBreak, FrontLineBreakClipPath);
        }

        /// <summary>
        /// 생존 막대 아래의 내 배팅 표시, 전투 상황 격자의 내 배팅 표시, 앞줄 붕괴 신호 띠를 만들고
        /// UI_BattlePhaseHUD에 연결합니다. 모두 꺼 둔 채로 저장하며 전투 중에 HUD가 켭니다.
        /// </summary>
        private static UI_SpectatorSignals EnsureSpectatorSignals(Transform root)
        {
            RectTransform statusBar = root.Find("StatusBar") as RectTransform;
            RectTransform redBar = statusBar != null ? statusBar.Find("RedTeam_Slider") as RectTransform : null;
            RectTransform blueBar = statusBar != null ? statusBar.Find("BlueTeam_Slider") as RectTransform : null;
            RectTransform timerBox = statusBar != null ? statusBar.Find("BattleTimer_Box") as RectTransform : null;
            if (statusBar == null || redBar == null || blueBar == null) return null;

            int layer = root.gameObject.layer;
            // 한글 글리프가 있는 HUD 글자의 폰트를 물려받습니다.
            TMP_Text styleSource = FindDescendant(root, "BallteSwap_Button")?.GetComponentInChildren<TMP_Text>(true);

            Transform overlay = root.Find(SpectatorOverlayName);
            bool created = overlay == null;
            if (created)
            {
                overlay = BuildSpectatorOverlay(root, styleSource, layer);
            }

            Transform badge = statusBar.Find(MyBetBadgeName);
            if (badge == null)
            {
                badge = BuildMyBetBadge(statusBar, styleSource, layer);
            }

            Transform battleGroup = FindDescendant(root, "Battle_Group");
            GameObject redTag = EnsureGridBetTag(battleGroup, "RedBet_Tag", "RedTeam_Title", styleSource, layer);
            GameObject blueTag = EnsureGridBetTag(battleGroup, "BlueBet_Tag", "BlueTeam_Title", styleSource, layer);

            UI_SpectatorSignals view = overlay.GetComponent<UI_SpectatorSignals>();
            if (view == null) view = overlay.gameObject.AddComponent<UI_SpectatorSignals>();

            Transform signal = overlay.Find(FrontLineSignalName);
            var serialized = new SerializedObject(view);
            SetObject(serialized, "m_BetBadge", badge as RectTransform);
            SetObject(serialized, "m_BetBadgeText", badge.Find("MyBet_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_RedGridTag", redTag);
            SetObject(serialized, "m_BlueGridTag", blueTag);
            SetObject(serialized, "m_Signal", signal as RectTransform);
            SetObject(serialized, "m_SignalBackground", signal != null ? signal.GetComponent<Image>() : null);
            SetObject(serialized, "m_SignalTitle", signal != null ? signal.Find("Signal_Title")?.GetComponent<TMP_Text>() : null);
            SetObject(serialized, "m_SignalDetail", signal != null ? signal.Find("Signal_Detail")?.GetComponent<TMP_Text>() : null);
            SetObject(serialized, "m_SignalFloor", root.Find("ItemAndSpeed_Area") as RectTransform);
            SetObject(serialized, "m_RedBar", redBar);
            SetObject(serialized, "m_BlueBar", blueBar);
            if (created)
            {
                // 건 팀의 생존 막대 바로 위에 둡니다. 막대와 타이머 아래는 맨 윗줄 유닛이 서는 자리입니다.
                // 팀 배팅은 가운데 타이머를 피해 바깥쪽에, 무승부는 같은 줄의 타이머 장식 위 가운데에 놓습니다.
                Vector2 badgeSize = ((RectTransform)badge).sizeDelta;
                float timerHalfWidth = timerBox != null ? timerBox.rect.width * 0.5f : 0f;
                float badgeCenterX = timerHalfWidth + 10f + badgeSize.x * 0.5f;
                float aboveBarY = GetEdgeBelowTop(statusBar, redBar, true) + 6f + badgeSize.y * 0.5f;
                serialized.FindProperty("m_RedBadgePosition").vector2Value = new Vector2(-badgeCenterX, aboveBarY);
                serialized.FindProperty("m_BlueBadgePosition").vector2Value = new Vector2(badgeCenterX, aboveBarY);
                serialized.FindProperty("m_DrawBadgePosition").vector2Value = new Vector2(0f, aboveBarY);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            UI_BattlePhaseHUD hud = root.GetComponent<UI_BattlePhaseHUD>();
            if (hud != null)
            {
                var hudSerialized = new SerializedObject(hud);
                SetObject(hudSerialized, "m_SpectatorSignals", view);
                hudSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return view;
        }

        /// <summary>
        /// 부모의 위쪽 가장자리를 0으로 볼 때 대상 사각형의 위쪽 또는 아래쪽 가장자리가 놓인 높이입니다.
        /// </summary>
        private static float GetEdgeBelowTop(RectTransform parent, RectTransform target, bool topEdge)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float edge = parent.InverseTransformPoint(corners[topEdge ? 1 : 0]).y;
            return edge - parent.rect.yMax;
        }

        private static Transform BuildSpectatorOverlay(Transform root, TMP_Text styleSource, int layer)
        {
            var overlayObject = new GameObject(SpectatorOverlayName, typeof(RectTransform));
            overlayObject.layer = layer;
            RectTransform overlay = (RectTransform)overlayObject.transform;
            overlay.SetParent(root, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;
            // 전장 위, 아이템 바와 하단 패널 아래에 그립니다.
            Transform spacer = root.Find("MainCameraArea_Spacer");
            overlay.SetSiblingIndex(spacer != null ? spacer.GetSiblingIndex() + 1 : 1);

            RectTransform signal = CreateCenteredRect(FrontLineSignalName, overlay, FrontLineSignalPosition, new Vector2(660f, 108f), layer);
            signal.anchorMin = new Vector2(0.5f, 1f);
            signal.anchorMax = new Vector2(0.5f, 1f);
            signal.anchoredPosition = FrontLineSignalPosition;

            // 팀 색으로 칠하는 띠입니다. 색은 재생할 때 정합니다.
            Image background = signal.gameObject.AddComponent<Image>();
            background.color = new Color(0.12f, 0.33f, 0.66f, 0.94f);
            background.raycastTarget = false;
            Outline frame = signal.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(0.05f, 0.04f, 0.03f, 0.9f);
            frame.effectDistance = new Vector2(4f, -4f);
            CanvasGroup group = signal.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            TMP_Text title = CreateWagerText("Signal_Title", signal, styleSource, string.Empty, new Vector2(0f, 18f), new Vector2(620f, 52f), 40f, true, layer);
            title.fontSizeMin = 28f;
            title.color = Color.white;
            TMP_Text detail = CreateWagerText("Signal_Detail", signal, styleSource, string.Empty, new Vector2(0f, -29f), new Vector2(620f, 34f), 24f, true, layer);
            detail.color = new Color(1f, 0.93f, 0.62f, 1f);

            signal.gameObject.SetActive(false);
            return overlay;
        }

        private static Transform BuildMyBetBadge(RectTransform statusBar, TMP_Text styleSource, int layer)
        {
            RectTransform badge = CreateCenteredRect(MyBetBadgeName, statusBar, Vector2.zero, new Vector2(380f, 44f), layer);
            badge.anchorMin = new Vector2(0.5f, 1f);
            badge.anchorMax = new Vector2(0.5f, 1f);

            Image background = badge.gameObject.AddComponent<Image>();
            background.color = new Color(0.07f, 0.09f, 0.14f, 0.92f);
            background.raycastTarget = false;
            Outline frame = badge.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(MyBetGold.r, MyBetGold.g, MyBetGold.b, 0.85f);
            frame.effectDistance = new Vector2(2f, -2f);

            TMP_Text text = CreateWagerText("MyBet_Text", badge, styleSource, string.Empty, Vector2.zero, new Vector2(360f, 36f), 24f, true, layer);
            text.color = MyBetGold;

            badge.gameObject.SetActive(false);
            return badge;
        }

        /// <summary>전투 상황 격자의 팀 이름 바로 아래에 내 배팅 표시를 만듭니다.</summary>
        private static GameObject EnsureGridBetTag(Transform battleGroup, string tagName, string titleName, TMP_Text styleSource, int layer)
        {
            if (battleGroup == null) return null;
            Transform existing = battleGroup.Find(tagName);
            if (existing != null) return existing.gameObject;

            RectTransform title = battleGroup.Find(titleName) as RectTransform;
            if (title == null) return null;

            TMP_Text text = CreateWagerText(tagName, battleGroup, styleSource, "내 배팅", Vector2.zero, new Vector2(220f, 34f), 26f, false, layer);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = title.anchorMin;
            rect.anchorMax = title.anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            float titleCenterY = title.anchoredPosition.y + (0.5f - title.pivot.y) * title.sizeDelta.y;
            rect.anchoredPosition = new Vector2(title.anchoredPosition.x + (0.5f - title.pivot.x) * title.sizeDelta.x, titleCenterY - 42f);
            text.color = MyBetGold;
            text.gameObject.SetActive(false);
            return text.gameObject;
        }

        /// <summary>사운드 카탈로그에 효과음 항목이 없으면 추가합니다. 이미 클립이 연결된 항목은 건드리지 않습니다.</summary>
        private static void EnsureSfxEntry(string id, string clipPath)
        {
            SoundCatalog catalog = AssetDatabase.LoadAssetAtPath<SoundCatalog>(SoundCatalogPath);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (catalog == null || clip == null)
            {
                Debug.LogError($"[StageBettingUiBuilder] SFX '{id}' was not registered. Catalog or clip is missing: {clipPath}");
                return;
            }

            var serialized = new SerializedObject(catalog);
            SerializedProperty entries = serialized.FindProperty("m_SfxEntries");
            SerializedProperty target = null;
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("m_Id").stringValue == id)
                {
                    target = entry;
                    break;
                }
            }

            if (target != null && target.FindPropertyRelative("m_Clip").objectReferenceValue != null) return;
            if (target == null)
            {
                entries.InsertArrayElementAtIndex(entries.arraySize);
                target = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                target.FindPropertyRelative("m_Id").stringValue = id;
            }

            target.FindPropertyRelative("m_Clip").objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        private static Sprite ResolveBillSprite(Transform root)
        {
            // 상단 바의 MY COL 아이콘과 같은 지폐 그림을 씁니다.
            Transform topBarIcon = FindDescendant(root, "NowColInfo_Background")?.Find("Image");
            Image icon = topBarIcon != null ? topBarIcon.GetComponent<Image>() : null;
            if (icon != null && icon.sprite != null) return icon.sprite;

            foreach (Object asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(BillSpriteSheetPath))
            {
                if (asset is Sprite sprite && sprite.name == BillSpriteName) return sprite;
            }

            Debug.LogWarning("[StageBettingUiBuilder] Bill sprite was not found; bill images were left empty.");
            return null;
        }

        private static RectTransform CreateCenteredRect(string name, Transform parent, Vector2 position, Vector2 size, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform CreateBoxButton(string name, Transform parent, Vector2 position, Vector2 size, Image boxSource, int layer)
        {
            RectTransform rect = CreateCenteredRect(name, parent, position, size, layer);
            Image image = rect.gameObject.AddComponent<Image>();
            if (boxSource != null)
            {
                image.sprite = boxSource.sprite;
                image.type = boxSource.type;
                image.color = boxSource.color;
                image.material = boxSource.material;
            }
            else
            {
                image.color = new Color(0.2f, 0.16f, 0.1f, 0.88f);
            }

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<UI_HoldRepeatTrigger>();
            return rect;
        }

        private static RectTransform CreateBillImage(string name, Transform parent, Vector2 position, float size, Sprite sprite, int layer)
        {
            RectTransform rect = CreateCenteredRect(name, parent, position, new Vector2(size, size), layer);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return rect;
        }

        /// <summary>기존 금액 글자의 폰트와 색을 그대로 물려받는 글자를 만듭니다.</summary>
        private static TMP_Text CreateWagerText(
            string name,
            Transform parent,
            TMP_Text styleSource,
            string value,
            Vector2 position,
            Vector2 size,
            float fontSize,
            bool autoSize,
            int layer)
        {
            RectTransform rect = CreateCenteredRect(name, parent, position, size, layer);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (styleSource != null)
            {
                text.font = styleSource.font;
                text.fontSharedMaterial = styleSource.fontSharedMaterial;
                text.color = styleSource.color;
                text.fontStyle = styleSource.fontStyle;
            }

            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            if (autoSize)
            {
                text.fontSizeMax = fontSize;
                text.fontSizeMin = 18f;
                text.enableAutoSizing = true;
            }

            return text;
        }

        [MenuItem("Tools/In The Arena/Install Result Save Recovery Controls")]
        public static void InstallSaveRecoveryControls()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ResultPrefabPath);
            try
            {
                AddSaveRecoveryControls(root.GetComponent<UI_StageResultPanel>());
                PrefabUtility.SaveAsPrefabAsset(root, ResultPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>레이아웃 그룹과 기존 버튼 스타일을 재사용해 상태별 조작 요소를 추가합니다.</summary>
        public static void AddSaveRecoveryControls(UI_StageResultPanel panel)
        {
            var serialized = new SerializedObject(panel);
            Button template = serialized.FindProperty("m_ReturnToLobbyButton").objectReferenceValue as Button;
            if (template == null || serialized.FindProperty("m_RetryButton").objectReferenceValue != null)
            {
                return;
            }

            Transform parent = template.transform.parent;
            TMP_Text sourceText = template.GetComponentInChildren<TMP_Text>(true);
            GameObject errorRoot = new GameObject("SaveStatusText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            errorRoot.transform.SetParent(parent, false);
            TMP_Text error = errorRoot.GetComponent<TMP_Text>();
            error.font = sourceText.font;
            error.fontSharedMaterial = sourceText.fontSharedMaterial;
            error.fontSize = 36f;
            error.alignment = TextAlignmentOptions.Center;
            error.raycastTarget = false;
            errorRoot.GetComponent<LayoutElement>().preferredHeight = 150f;

            Button retry = Object.Instantiate(template, parent);
            retry.name = "RetrySaveButton";
            retry.onClick = new Button.ButtonClickedEvent();
            retry.GetComponentInChildren<TMP_Text>(true).text = "RETRY SAVE";

            Button giveUp = Object.Instantiate(template, parent);
            giveUp.name = "GiveUpSaveButton";
            giveUp.onClick = new Button.ButtonClickedEvent();
            TMP_Text giveUpText = giveUp.GetComponentInChildren<TMP_Text>(true);
            giveUpText.text = "GIVE UP";

            if (parent.GetComponent<LayoutGroup>() == null)
            {
                RectTransform errorRect = (RectTransform)errorRoot.transform;
                errorRect.anchorMin = errorRect.anchorMax = new Vector2(0.5f, 0f);
                errorRect.pivot = new Vector2(0.5f, 0f);
                errorRect.anchoredPosition = new Vector2(0f, 220f);
                errorRect.sizeDelta = new Vector2(620f, 100f);
                error.fontSize = 28f;
                error.enableAutoSizing = true;
                error.fontSizeMin = 22f;
                error.fontSizeMax = 28f;

                ConfigureRecoveryButton(retry, -145f);
                ConfigureRecoveryButton(giveUp, 145f);
            }

            foreach (Transform child in errorRoot.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = parent.gameObject.layer;
            foreach (Transform child in retry.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = parent.gameObject.layer;
            foreach (Transform child in giveUp.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = parent.gameObject.layer;

            serialized.FindProperty("m_ErrorText").objectReferenceValue = error;
            serialized.FindProperty("m_RetryButton").objectReferenceValue = retry;
            serialized.FindProperty("m_GiveUpButton").objectReferenceValue = giveUp;
            serialized.FindProperty("m_GiveUpButtonText").objectReferenceValue = giveUpText;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            errorRoot.SetActive(false);
            retry.gameObject.SetActive(false);
            giveUp.gameObject.SetActive(false);
        }

        private static void ConfigureRecoveryButton(Button button, float x)
        {
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(x, 90f);
            rect.sizeDelta = new Vector2(280f, 115f);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            label.enableAutoSizing = true;
            label.fontSizeMin = 22f;
            label.fontSizeMax = 30f;
        }

        [MenuItem("Tools/In The Arena/Rebuild Stage Betting UI")]
        /// <summary>편집 중인 씬과 변경 범위를 확인한 뒤 UI 에셋을 갱신합니다.</summary>
        public static void Rebuild()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
                !EditorUtility.DisplayDialog("UI 재생성", "배팅/결과 프리팹과 MainGame/Debug 씬의 UI 연결을 갱신합니다. 기존 수동 편집을 확인하십시오.", "갱신", "취소"))
            {
                return;
            }
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildBettingPrefab();
                GameObject resultPrefab = BuildStageResultPrefab();
                BindScene("Assets/Scenes/MainGame.unity", resultPrefab);
                BindScene("Assets/Scenes/Debug.unity", resultPrefab);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[StageBettingUiBuilder] Stage/Betting UI 생성 및 씬 연결 완료");
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
            }
        }

        [MenuItem("Tools/In The Arena/Install New MainGame Betting UI")]
        /// <summary>편집 중인 씬과 변경 범위를 확인한 뒤 UI 에셋을 갱신합니다.</summary>
        public static void InstallNewMainGameBettingUi()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ||
                !EditorUtility.DisplayDialog("UI 재생성", "배팅/결과 프리팹과 MainGame/Debug 씬의 UI 연결을 갱신합니다. 기존 수동 편집을 확인하십시오.", "갱신", "취소"))
            {
                return;
            }
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildNewBettingPrefab();
                UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity", OpenSceneMode.Single);
                BettingPhase phase = Object.FindAnyObjectByType<BettingPhase>(FindObjectsInactive.Include);
                GameObject oldUi = GameObject.Find("BettingPhaseUI");
                GameObject newUi = GameObject.Find("UI_BettingPhase");
                if (phase == null || (oldUi == null && newUi == null))
                {
                    Debug.LogError("[StageBettingUiBuilder] MainGame betting phase or legacy UI was not found.");
                    return;
                }

                if (oldUi != null)
                {
                    Transform parent = oldUi.transform.parent;
                    int siblingIndex = oldUi.transform.GetSiblingIndex();
                    bool active = oldUi.activeSelf;
                    newUi = (GameObject)PrefabUtility.InstantiatePrefab(
                        AssetDatabase.LoadAssetAtPath<GameObject>(NewBettingPrefabPath), parent);
                    newUi.name = "UI_BettingPhase";
                    newUi.transform.SetSiblingIndex(siblingIndex);
                    newUi.SetActive(active);
                    Object.DestroyImmediate(oldUi);
                }

                EnsureNewControls(newUi.transform);
                BindNewBettingPhase(phase, newUi.transform);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[StageBettingUiBuilder] New MainGame betting UI installed.");
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
            }
        }

        private static void BuildNewBettingPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(NewBettingPrefabPath);
            try
            {
                EnsureNewControls(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, NewBettingPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureNewControls(Transform root)
        {
            Transform details = FindDescendant(root, "BettingDetails_Area") ?? root;
            Transform oddEven = FindDescendant(root, "OddEven_Group");
            if (oddEven == null)
            {
                Transform firstGroup = FindDescendant(root, "FirstAnnihilated_Group");
                if (firstGroup != null)
                {
                    oddEven = Object.Instantiate(firstGroup.gameObject, details).transform;
                    oddEven.name = "OddEven_Group";
                    TMP_Text label = FindDescendant(oddEven, "Label_Text")?.GetComponent<TMP_Text>();
                    if (label != null) label.text = "ODD / EVEN";
                }
            }

            Transform survivingRowGroup = FindDescendant(root, "SurvivingSlots_Group");
            TMP_Text survivingRowLabel = FindDescendant(survivingRowGroup, "Label_Text")?.GetComponent<TMP_Text>();
            if (survivingRowLabel != null) survivingRowLabel.text = "마지막 생존 행";
            if (survivingRowGroup != null && survivingRowGroup.GetComponentInChildren<TMP_Dropdown>(true) == null)
            {
                TMP_Dropdown source = FindDescendant(root, "FirstAnnihilated_Group")
                    ?.GetComponentInChildren<TMP_Dropdown>(true);
                if (source != null)
                {
                    GameObject dropdown = Object.Instantiate(source.gameObject, survivingRowGroup);
                    dropdown.name = "SurvivingRow_Dropdown";
                    Transform guide = FindDescendant(survivingRowGroup, "Guide_Text");
                    if (guide != null) Object.DestroyImmediate(guide.gameObject);
                }
            }

            TMP_Text firstColumnLabel = FindDescendant(FindDescendant(root, "FirstAnnihilated_Group"), "Label_Text")
                ?.GetComponent<TMP_Text>();
            if (firstColumnLabel != null) firstColumnLabel.text = "첫 전멸 열";
            UpdateTeamBettingLabels(root);

            Transform stamp = FindDescendant(root, "ConfirmStamp_Group") ?? FindDescendant(root, "BottomBar");
            if (stamp != null && FindDescendant(stamp, "Validation_Text") == null)
            {
                GameObject validation = new GameObject("Validation_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                validation.transform.SetParent(stamp, false);
                RectTransform rect = (RectTransform)validation.transform;
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, -24f);
                rect.sizeDelta = new Vector2(620f, 36f);
                TMP_Text text = validation.GetComponent<TMP_Text>();
                text.font = TMP_Settings.defaultFontAsset;
                text.fontSize = 20f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(1f, 0.4f, 0.35f);
            }

            foreach (Button itemButton in root.GetComponentsInChildren<Button>(true))
            {
                if (itemButton.name.StartsWith("ItemSlot_")) itemButton.interactable = false;
            }

            EnsureUnitSlots(FindDescendant(root, "RedFaction_Group"));
            EnsureUnitSlots(FindDescendant(root, "BlueFaction_Group"));
            // 프리팹을 다시 만들어도 지폐 판돈 입력과 연습 안내 띠가 빠지지 않도록 같은 설치 단계를 거칩니다.
            EnsureBillWagerControls(root);
            EnsurePracticeGuide(root);
        }

        private static void EnsureUnitSlots(Transform factionGroup)
        {
            if (factionGroup == null) return;
            foreach (Transform slot in factionGroup.GetComponentsInChildren<Transform>(true))
            {
                if (!slot.name.StartsWith("UnitSlot_")) continue;
                Image image = slot.GetComponent<Image>();
                Button button = slot.GetComponent<Button>() ?? slot.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.None;
                button.interactable = false;
                if (slot.GetComponentInChildren<TMP_Text>(true) != null) continue;

                GameObject label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                label.transform.SetParent(slot, false);
                RectTransform rect = (RectTransform)label.transform;
                Stretch(rect, 4f, 4f, 4f, 4f);
                TMP_Text text = label.GetComponent<TMP_Text>();
                text.font = TMP_Settings.defaultFontAsset;
                text.fontSize = 14f;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.color = Color.black;
            }
        }

        private static void BindNewBettingPhase(BettingPhase phase, Transform root)
        {
            Transform redGroup = FindDescendant(root, "RedFaction_Group");
            Transform blueGroup = FindDescendant(root, "BlueFaction_Group");
            Button[] redSlots = FindDescendantButtons(redGroup, "UnitSlot_", 6);
            Button[] blueSlots = FindDescendantButtons(blueGroup, "UnitSlot_", 6);

            var serialized = new SerializedObject(phase);
            SetObject(serialized, "m_BettingCanvasGroup", root.GetComponent<CanvasGroup>());
            SetObject(serialized, "m_WagerInput", FindDescendant(root, "BetAmount_InputField")?.GetComponent<TMP_InputField>());
            SetObject(serialized, "m_WinningTeamDropdown", FindDescendant(root, "WinningTeam_Dropdown")?.GetComponent<TMP_Dropdown>());
            SetObject(serialized, "m_GameEndTimeDropdown", FindDescendant(root, "GameEndTime_Dropdown")?.GetComponent<TMP_Dropdown>());
            SetObject(serialized, "m_OddEvenDropdown", FindDescendant(root, "OddEven_Group")?.GetComponentInChildren<TMP_Dropdown>(true));
            SetObject(serialized, "m_FirstAnnihilatedDropdown", FindDescendant(root, "FirstAnnihilated_Group")?.GetComponentInChildren<TMP_Dropdown>(true));
            SetObject(serialized, "m_SurvivingRowDropdown", FindDescendant(root, "SurvivingRow_Dropdown")?.GetComponent<TMP_Dropdown>());
            SetObject(serialized, "m_GameEndTimeDropdownRoot", FindDescendant(root, "GameEndTime_Group")?.gameObject);
            SetObject(serialized, "m_OddEvenDropdownRoot", FindDescendant(root, "OddEven_Group")?.gameObject);
            SetObject(serialized, "m_FirstAnnihilatedDropdownRoot", FindDescendant(root, "FirstAnnihilated_Group")?.gameObject);
            SetObject(serialized, "m_SurvivingRowDropdownRoot", FindDescendant(root, "SurvivingSlots_Group")?.gameObject);
            SetObject(serialized, "m_NewRoundText", FindDescendant(root, "RoundInfo_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_NewCurrentCallText", FindDescendant(root, "Money_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_NewMultiplierText", FindDescendant(root, "Multiplier_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_ValidationText", FindDescendant(root, "Validation_Text")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_ConfirmBetButton", FindDescendant(root, "ConfirmBet_Button")?.GetComponent<Button>());
            SetArray(serialized, "m_RedSurvivingSlotButtons", redSlots);
            SetArray(serialized, "m_BlueSurvivingSlotButtons", blueSlots);
            SetTextArray(serialized, "m_RedSurvivingSlotTexts", FindSlotTexts(redSlots));
            SetTextArray(serialized, "m_BlueSurvivingSlotTexts", FindSlotTexts(blueSlots));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child;
            }
            return null;
        }

        private static TMP_Text[] FindSlotTexts(IReadOnlyList<Button> buttons)
        {
            var texts = new TMP_Text[buttons.Count];
            for (int i = 0; i < buttons.Count; i++)
                texts[i] = buttons[i] != null ? buttons[i].GetComponentInChildren<TMP_Text>(true) : null;
            return texts;
        }

        private static Button[] FindDescendantButtons(Transform root, string prefix, int count)
        {
            var buttons = new Button[count];
            if (root == null) return buttons;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                for (int i = 0; i < count; i++)
                {
                    if (button.name == $"{prefix}{i + 1}") buttons[i] = button;
                }
            }
            return buttons;
        }

        private static void SetTextArray(SerializedObject serialized, string propertyName, IReadOnlyList<TMP_Text> texts)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null) return;
            property.arraySize = texts.Count;
            for (int i = 0; i < texts.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = texts[i];
        }

        private static void BuildBettingPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BettingPrefabPath);
            try
            {
                Transform previous = root.transform.Find("BettingControls");
                if (previous != null) Object.DestroyImmediate(previous.gameObject);
                Transform legacy = root.transform.Find("Betting");
                if (legacy != null) legacy.gameObject.SetActive(false);

                GameObject controls = CreatePanel("BettingControls", root.transform, new Color(0.05f, 0.06f, 0.08f, 0.94f));
                RectTransform controlsRect = (RectTransform)controls.transform;
                controlsRect.anchorMin = new Vector2(0.04f, 0.02f);
                controlsRect.anchorMax = new Vector2(0.96f, 0.52f);
                controlsRect.offsetMin = Vector2.zero;
                controlsRect.offsetMax = Vector2.zero;

                var layout = controls.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(16, 16, 12, 12);
                layout.spacing = 7f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlHeight = true;
                layout.childControlWidth = true;
                layout.childForceExpandHeight = false;
                layout.childForceExpandWidth = true;

                GameObject summary = CreateRow("Summary", controls.transform, 48f);
                TMP_Text currentCall = CreateText("CurrentCallText", summary.transform, "500 Call");
                TMP_Text wagerCall = CreateText("WagerCallText", summary.transform, "500 Call");
                TMP_Text multiplier = CreateText("MultiplierText", summary.transform, "×0");
                TMP_Text payout = CreateText("EstimatedPayoutText", summary.transform, "0 Call");

                Slider wagerSlider = CreateSlider("WagerSlider", controls.transform);

                GameObject factionRoot = CreateRow("FactionBetRoot", controls.transform, 52f);
                CreateText("Label", factionRoot.transform, "Faction");
                Button red = CreateButton("RedButton", factionRoot.transform, "RED", new Color(0.8f, 0.2f, 0.2f));
                Button blue = CreateButton("BlueButton", factionRoot.transform, "BLUE", new Color(0.2f, 0.45f, 0.9f));
                Button draw = CreateButton("DrawButton", factionRoot.transform, "DRAW", new Color(0.45f, 0.45f, 0.45f));
                Button clear = CreateButton("ClearFactionButton", factionRoot.transform, "NONE", new Color(0.25f, 0.25f, 0.25f));

                GameObject timeRoot = CreateRow("RemainingTimeRoot", controls.transform, 52f);
                CreateText("Label", timeRoot.transform, "Time");
                Button[] timeButtons = CreateButtons(timeRoot.transform,
                    new[] { "0-5", "5-10", "10-15", "15-20", "20+" }, "Time");

                GameObject survivorRoot = CreateRow("SurvivingSlotsRoot", controls.transform, 52f);
                CreateText("Label", survivorRoot.transform, "Alive Slots");
                Button[] survivorButtons = CreateButtons(survivorRoot.transform,
                    new[] { "1", "2", "3", "4", "5", "6" }, "Survivor");

                GameObject oddEvenRoot = CreateRow("OddEvenRoot", controls.transform, 52f);
                CreateText("Label", oddEvenRoot.transform, "Alive Count");
                Button[] oddEvenButtons = CreateButtons(oddEvenRoot.transform,
                    new[] { "ODD", "EVEN" }, "OddEven");

                GameObject firstRoot = CreateRow("FirstEliminatedSlotRoot", controls.transform, 52f);
                CreateText("Label", firstRoot.transform, "First Out");
                Button[] firstButtons = CreateButtons(firstRoot.transform,
                    new[] { "1", "2", "3", "4", "5", "6" }, "FirstOut");

                TMP_Text validation = CreateText("ValidationText", controls.transform, string.Empty);
                validation.color = new Color(1f, 0.45f, 0.35f);
                validation.fontSize = 22f;
                validation.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

                Button confirm = CreateButton("ConfirmBetButton", controls.transform, "CONFIRM BET", new Color(0.18f, 0.72f, 0.3f));
                confirm.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;

                PrefabUtility.SaveAsPrefabAsset(root, BettingPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject BuildStageResultPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ResultPrefabPath) != null)
            {
                InstallSaveRecoveryControls();
                return AssetDatabase.LoadAssetAtPath<GameObject>(ResultPrefabPath);
            }

            GameObject root = new GameObject(
                "UI_StageResultPanel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(CanvasGroup),
                typeof(UI_StageResultPanel));
            RectTransform rootRect = (RectTransform)root.transform;
            Stretch(rootRect);

            GameObject background = CreatePanel("Background", root.transform, new Color(0.03f, 0.035f, 0.05f, 0.97f));
            Stretch((RectTransform)background.transform);

            var layout = background.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(90, 90, 360, 360);
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;

            TMP_Text title = CreateText("TitleText", background.transform, "STAGE CLEAR");
            title.fontSize = 74f;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 110f;
            TMP_Text current = CreateText("CurrentCallText", background.transform, "Current  0 Call");
            current.fontSize = 42f;
            current.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
            TMP_Text target = CreateText("TargetCallText", background.transform, "Target  0 Call");
            target.fontSize = 42f;
            target.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
            Button lobby = CreateButton("ReturnToLobbyButton", background.transform, "RETURN TO LOBBY", new Color(0.18f, 0.65f, 0.3f));
            lobby.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;

            var serialized = new SerializedObject(root.GetComponent<UI_StageResultPanel>());
            serialized.FindProperty("m_TitleText").objectReferenceValue = title;
            serialized.FindProperty("m_CurrentCallText").objectReferenceValue = current;
            serialized.FindProperty("m_TargetCallText").objectReferenceValue = target;
            serialized.FindProperty("m_ReturnToLobbyButton").objectReferenceValue = lobby;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ResultPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BindScene(string scenePath, GameObject resultPrefab)
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            BettingPhase bettingPhase = Object.FindAnyObjectByType<BettingPhase>(FindObjectsInactive.Include);
            GameObject bettingUi = GameObject.Find("BettingPhaseUI");
            if (bettingPhase != null && bettingUi != null)
            {
                BindBettingPhase(bettingPhase, bettingUi.transform);
            }

            UI_StageResultPanel existing = Object.FindAnyObjectByType<UI_StageResultPanel>(FindObjectsInactive.Include);
            if (existing == null)
            {
                UI_Root uiRoot = Object.FindAnyObjectByType<UI_Root>(FindObjectsInactive.Include);
                if (uiRoot != null)
                {
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(resultPrefab, uiRoot.transform);
                    instance.name = "UI_StageResultPanel";
                    instance.SetActive(false);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BindBettingPhase(BettingPhase phase, Transform uiRoot)
        {
            Transform controls = uiRoot.Find("BettingControls");
            if (controls == null) return;

            var serialized = new SerializedObject(phase);
            SetObject(serialized, "m_BettingCanvasGroup", uiRoot.GetComponent<CanvasGroup>());
            SetObject(serialized, "m_WagerSlider", controls.Find("WagerSlider")?.GetComponent<Slider>());
            SetObject(serialized, "m_CurrentCallText", FindComponent<TMP_Text>(controls, "Summary/CurrentCallText"));
            SetObject(serialized, "m_WagerCallText", FindComponent<TMP_Text>(controls, "Summary/WagerCallText"));
            SetObject(serialized, "m_MultiplierText", FindComponent<TMP_Text>(controls, "Summary/MultiplierText"));
            SetObject(serialized, "m_EstimatedPayoutText", FindComponent<TMP_Text>(controls, "Summary/EstimatedPayoutText"));
            SetObject(serialized, "m_FactionBetRoot", controls.Find("FactionBetRoot")?.gameObject);
            SetObject(serialized, "m_RedButton", FindComponent<Button>(controls, "FactionBetRoot/RedButton"));
            SetObject(serialized, "m_BlueButton", FindComponent<Button>(controls, "FactionBetRoot/BlueButton"));
            SetObject(serialized, "m_DrawButton", FindComponent<Button>(controls, "FactionBetRoot/DrawButton"));
            SetObject(serialized, "m_ClearFactionButton", FindComponent<Button>(controls, "FactionBetRoot/ClearFactionButton"));
            SetObject(serialized, "m_RemainingTimeRoot", controls.Find("RemainingTimeRoot")?.gameObject);
            SetArray(serialized, "m_RemainingTimeButtons", FindButtons(controls.Find("RemainingTimeRoot"), "Time", 5));
            SetObject(serialized, "m_SurvivingSlotsRoot", controls.Find("SurvivingSlotsRoot")?.gameObject);
            SetArray(serialized, "m_SurvivingSlotButtons", FindButtons(controls.Find("SurvivingSlotsRoot"), "Survivor", 6));
            SetObject(serialized, "m_OddEvenRoot", controls.Find("OddEvenRoot")?.gameObject);
            SetArray(serialized, "m_OddEvenButtons", FindButtons(controls.Find("OddEvenRoot"), "OddEven", 2));
            SetObject(serialized, "m_FirstEliminatedSlotRoot", controls.Find("FirstEliminatedSlotRoot")?.gameObject);
            SetArray(serialized, "m_FirstEliminatedSlotButtons", FindButtons(controls.Find("FirstEliminatedSlotRoot"), "FirstOut", 6));
            SetObject(serialized, "m_ValidationText", controls.Find("ValidationText")?.GetComponent<TMP_Text>());
            SetObject(serialized, "m_ConfirmBetButton", controls.Find("ConfirmBetButton")?.GetComponent<Button>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObject(SerializedObject serialized, string propertyName, Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null) property.objectReferenceValue = value;
        }

        private static void SetArray(SerializedObject serialized, string propertyName, IReadOnlyList<Button> buttons)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null) return;
            property.arraySize = buttons.Count;
            for (int i = 0; i < buttons.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
        }

        private static T FindComponent<T>(Transform root, string path) where T : Component
        {
            return root.Find(path)?.GetComponent<T>();
        }

        private static Button[] FindButtons(Transform root, string prefix, int count)
        {
            var buttons = new Button[count];
            for (int i = 0; i < count; i++)
                buttons[i] = root?.Find($"{prefix}{i + 1}")?.GetComponent<Button>();
            return buttons;
        }

        private static Button[] CreateButtons(Transform parent, IReadOnlyList<string> labels, string prefix)
        {
            var result = new Button[labels.Count];
            for (int i = 0; i < labels.Count; i++)
                result[i] = CreateButton($"{prefix}{i + 1}", parent, labels[i], new Color(0.2f, 0.24f, 0.3f));
            return result;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateRow(string name, Transform parent, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = true;
            go.GetComponent<LayoutElement>().preferredHeight = height;
            return go;
        }

        private static TMP_Text CreateText(string name, Transform parent, string value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 28f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = CreateText("Label", go.transform, label);
            text.fontSize = 22f;
            Stretch((RectTransform)text.transform);
            return button;
        }

        private static Slider CreateSlider(string name, Transform parent)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            root.transform.SetParent(parent, false);
            root.GetComponent<LayoutElement>().preferredHeight = 48f;

            GameObject background = CreatePanel("Background", root.transform, new Color(0.15f, 0.16f, 0.2f));
            Stretch((RectTransform)background.transform, 0f, 0f, 0f, 0f);
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            Stretch((RectTransform)fillArea.transform, 8f, 8f, 8f, 8f);
            GameObject fill = CreatePanel("Fill", fillArea.transform, new Color(0.2f, 0.8f, 0.35f));
            Stretch((RectTransform)fill.transform);
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            Stretch((RectTransform)handleArea.transform, 8f, 8f, 8f, 8f);
            GameObject handle = CreatePanel("Handle", handleArea.transform, Color.white);
            RectTransform handleRect = (RectTransform)handle.transform;
            handleRect.sizeDelta = new Vector2(28f, 44f);

            Slider slider = root.GetComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float bottom = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
#endif
