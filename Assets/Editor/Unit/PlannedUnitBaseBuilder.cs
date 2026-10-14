#if UNITY_EDITOR
using System;
using System.Linq;
using InTheArena.UI;
using InTheArena.Unit;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnitComponent = InTheArena.Unit.Unit;

namespace InTheArena.Editor.Unit
{
    /// <summary>Creates the sprite-backed units from the unit proposal, without skills.</summary>
    public static class PlannedUnitBaseBuilder
    {
        private const string DataRoot = "Assets/ScriptableObject/Unit/Unit_Base/";
        private const string AttackRoot = "Assets/ScriptableObject/Unit/Unit_Attack/";

        private sealed class Spec
        {
            public string Id, Name, Description, Blue, Red;
            public UnitStat Stat;
            public int[] Idle, Walk, Attack, Hit, Death;
            public bool Attacks = true, Ranged;
        }

        // The proposal's radar charts have no numeric scale. These are initial test values,
        // in the existing game's scale; never overwrite existing balanced UnitData assets.
        private static readonly Spec[] Specs =
        {
            Make("Nun", "수녀", "마을의 천사", "MiniNun", "MiniNunRed", 70, 0, 1, .65f, .95f, 4, 0,4, 7,6, 0,0, 16,2, 18,4, false),
            Make("Miner", "광부", "다이아몬드 곡괭이", "MiniMiner", "MiniMinerRed", 90, 24, 3, .5f, .85f, 1.1f, 0,4, 15,6, 10,5, 29,2, 31,4),
            Make("GraveDigger", "도굴꾼", "묘지의 감시자", "MiniGraveDigger", "MiniGraveDiggerRed", 80, 22, 2, .6f, .95f, 1.2f, 0,4, 23,6, 32,6, 38,2, 40,6),
            Make("Boar", "돼지", "숲속의 탱크", "MiniBoarBlue", "MiniBoarRed", 95, 23, 4, .55f, 1.2f, 1, 0,4, 4,4, 11,5, 16,2, 18,4),
            Make("Deer", "사슴", "숲의 수호자", "MiniDeerBlue", "MiniDeerRed", 80, 25, 2, .6f, 1.4f, 1.2f, 0,4, 4,4, 11,5, 23,2, 25,4),
            Make("Wolf", "늑대", "숲의 지휘자", "MiniWolfBlue", "MiniWolfRed", 80, 18, 2, .8f, 1.5f, 1, 0,4, 4,6, 14,5, 31,2, 33,4),
            Make("Bear", "곰", "숲의 지배자", "MiniBearBlue", "MiniBearRed", 120, 18, 7, .4f, .75f, 1.2f, 0,4, 4,6, 13,6, 34,2, 36,4),
            Make("Cavalier", "기병", "달리는 기사", "MiniCavalierMan", "MiniCavalierManRed", 110, 19, 6, .5f, 1.6f, 1.4f, 0,8, 8,6, 23,7, 30,2, 32,6),
            Make("Crossbow", "석궁병", "강력한 한 발", "MiniCrossBowMan", "MiniCrossBowManRed", 70, 32, 2, .4f, .7f, 4.5f, 0,4, 4,6, 13,10, 27,3, 30,4, true, true),
            Make("Prince", "왕자", "의지의 용사", "MiniPrinceMan", "MiniPrinceManRed", 100, 25, 4, .65f, 1.1f, 1.2f, 0,4, 4,6, 15,6, 21,3, 24,6)
        };

        private static Spec Make(string id, string name, string description, string blue, string red,
            float hp, float power, float defense, float speed, float move, float range,
            int idle, int idleCount, int walk, int walkCount, int attack, int attackCount,
            int hit, int hitCount, int death, int deathCount, bool attacks = true, bool ranged = false)
            => new Spec
            {
                Id = id, Name = name, Description = description, Blue = blue, Red = red,
                Stat = new UnitStat { maxHp = hp, attackPower = power, defense = defense,
                    attackSpeed = speed, moveSpeed = move, attackRange = range },
                Idle = Enumerable.Range(idle, idleCount).ToArray(),
                Walk = Enumerable.Range(walk, walkCount).ToArray(),
                Attack = Enumerable.Range(attack, attackCount).ToArray(),
                Hit = Enumerable.Range(hit, hitCount).ToArray(),
                Death = Enumerable.Range(death, deathCount).ToArray(),
                Attacks = attacks, Ranged = ranged
            };

        [MenuItem("Tools/In The Arena/Create Missing Planned Unit Bases")]
        public static void CreateMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Create units in Edit Mode.");
            SlicePrinceIfMissing();
            foreach (Spec spec in Specs)
            {
                Sprite[] blue = LoadFrames("BlueSide", spec.Blue);
                Sprite[] red = LoadFrames("RedSide", spec.Red);
                if (blue.Length == 0 || blue.Length != red.Length ||
                    !blue.Zip(red, (a,b) => a.rect == b.rect).All(equal => equal))
                    throw new InvalidOperationException(spec.Id + ": team sprite layouts do not match.");
                if (spec.Idle.Concat(spec.Walk).Concat(spec.Attack).Concat(spec.Hit).Concat(spec.Death)
                    .Any(i => i >= blue.Length))
                    throw new InvalidOperationException(spec.Id + ": animation frame is missing.");
            }
            foreach (Spec spec in Specs) CreateUnitIfMissing(spec);
            AddCatalogRegion("센트럴 외곽 마을 뒷산 입구", "Nun", "Miner", "GraveDigger");
            AddCatalogRegion("숲 길", "Boar", "Deer", "Wolf", "Bear");
            AddCatalogRegion("왕궁 원정대 캠프", "Cavalier", "Crossbow", "Prince");
            AssetDatabase.SaveAssets();
            Debug.Log("[PlannedUnitBaseBuilder] 10 planned unit bases available; skills deferred.");
        }

        private static Sprite[] LoadFrames(string side, string sheet)
            => AssetDatabase.LoadAllAssetsAtPath($"Assets/Sprites/Unit/{side}/{sheet}.png")
                .OfType<Sprite>().OrderBy(s => int.Parse(s.name[(s.name.LastIndexOf('_') + 1)..])).ToArray();

        private static void SlicePrinceIfMissing()
        {
            const string path = "Assets/Sprites/Unit/BlueSide/MiniPrinceMan.png";
            if (LoadFrames("BlueSide", "MiniPrinceMan").Length > 0) return;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var source = (TextureImporter)AssetImporter.GetAtPath("Assets/Sprites/Unit/RedSide/MiniPrinceManRed.png");
            var sourceProvider = factories.GetSpriteEditorDataProviderFromObject(source);
            sourceProvider.InitSpriteEditorDataProvider();
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = source.spritePixelsPerUnit;
            importer.filterMode = source.filterMode;
            importer.textureCompression = source.textureCompression;
            importer.mipmapEnabled = source.mipmapEnabled;
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = sourceProvider.GetSpriteRects().Select(r => new SpriteRect
            {
                name = r.name.Replace("MiniPrinceManRed", "MiniPrinceMan"),
                rect = r.rect, pivot = r.pivot, alignment = r.alignment,
                border = r.border, spriteID = GUID.Generate()
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void CreateUnitIfMissing(Spec spec)
        {
            string path = DataRoot + "UnitData_" + spec.Id + ".asset";
            if (AssetDatabase.LoadAssetAtPath<UnitData>(path) != null) return;
            Sprite[] blue = LoadFrames("BlueSide", spec.Blue);
            Sprite[] red = LoadFrames("RedSide", spec.Red);
            AnimatorController controller = CreateController(spec, blue);
            var attack = AssetDatabase.LoadAssetAtPath<BasicAttackData>(AttackRoot + "BasicAttackData_" + spec.Id + ".asset");
            if (attack == null)
            {
                attack = ScriptableObject.CreateInstance<BasicAttackData>();
                AttackDeliveryDefinition delivery = new ImmediateAttackDelivery();
                if (spec.Ranged)
                {
                    var projectile = new HomingProjectileAttackDelivery();
                    projectile.ConfigureForEditor(AssetDatabase.LoadAssetAtPath<ProjectileData>(AttackRoot + "ProjectileData_Arrow.asset"));
                    delivery = projectile;
                }
                attack.ConfigureForEditor(1, .05f, .25f, delivery, new PrimaryDamageAttackEffect());
                AssetDatabase.CreateAsset(attack, AttackRoot + "BasicAttackData_" + spec.Id + ".asset");
            }
            string prefabPath = "Assets/Prefabs/Unit/Unit_" + spec.Id + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                GameObject root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Unit/Unit_Peasant.prefab");
                try
                {
                    root.name = "Unit_" + spec.Id;
                    root.GetComponent<Animator>().runtimeAnimatorController = controller;
                    root.GetComponent<SpriteRenderer>().sprite = blue[0];
                    var unit = new SerializedObject(root.GetComponent<UnitComponent>());
                    SerializedProperty frames = unit.FindProperty("m_RedTeamSprites");
                    frames.arraySize = red.Length;
                    for (int i = 0; i < red.Length; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = red[i];
                    unit.ApplyModifiedPropertiesWithoutUndo();
                    prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                // The template Animator can restore its serialized default during prefab saving.
                // Persist the initial frame on the asset after unloading that isolated scene.
                var renderer = new SerializedObject(prefab.GetComponent<SpriteRenderer>());
                renderer.FindProperty("m_Sprite").objectReferenceValue = blue[0];
                renderer.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SavePrefabAsset(prefab);
            }
            // Configure fully before persisting, to avoid OnValidate seeing half-created assets.
            UnitData data = ScriptableObject.CreateInstance<UnitData>();
            var so = new SerializedObject(data);
            so.FindProperty("m_UnitName").stringValue = spec.Id;
            so.FindProperty("m_DisplayName").stringValue = spec.Name;
            so.FindProperty("m_Description").stringValue = spec.Description;
            so.FindProperty("m_AttackType").enumValueIndex = spec.Ranged ? 1 : 0;
            so.FindProperty("m_BasicAttackEnabled").boolValue = spec.Attacks;
            so.FindProperty("m_BasicAttackData").objectReferenceValue = attack;
            so.FindProperty("m_UnitPrefab").objectReferenceValue = prefab;
            so.FindProperty("m_RedPortrait").objectReferenceValue = red[0];
            so.FindProperty("m_BluePortrait").objectReferenceValue = blue[0];
            so.FindProperty("m_AIData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AIData>("Assets/ScriptableObject/Unit/Unit_AI/AIData_Default.asset");
            SerializedProperty stat = so.FindProperty("m_BaseStat");
            stat.FindPropertyRelative("maxHp").floatValue = spec.Stat.maxHp;
            stat.FindPropertyRelative("attackPower").floatValue = spec.Stat.attackPower;
            stat.FindPropertyRelative("defense").floatValue = spec.Stat.defense;
            stat.FindPropertyRelative("attackSpeed").floatValue = spec.Stat.attackSpeed;
            stat.FindPropertyRelative("moveSpeed").floatValue = spec.Stat.moveSpeed;
            stat.FindPropertyRelative("attackRange").floatValue = spec.Stat.attackRange;
            so.FindProperty("m_SkillDatas").arraySize = 0;
            so.FindProperty("m_StartingStatusEffects").arraySize = 0;
            so.FindProperty("m_VisualRadius").floatValue = spec.Id == "Cavalier" ? .6f : .5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, path);
        }

        private static AnimatorController CreateController(Spec spec, Sprite[] sprites)
        {
            string folder = "Assets/Animator/Unit/" + spec.Id;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Animator/Unit", spec.Id);
            string path = folder + "/Unit_" + spec.Id + ".controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null) return existing;
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var idle = AddState("Idle", spec.Idle, true);
            var walk = AddState("Walk", spec.Walk, true);
            machine.defaultState = idle;
            Transition(idle, walk, false).AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            Transition(walk, idle, false).AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");
            if (spec.Attacks) Transition(AddState("Attack", spec.Attack, false), idle, true);
            Transition(AddState("Hit", spec.Hit, false), idle, true);
            AddState("Death", spec.Death, false);
            return controller;

            AnimatorState AddState(string name, int[] indices, bool loop)
            {
                var clip = new AnimationClip { name = name, frameRate = 12 };
                var frames = indices.Select((index, i) => new ObjectReferenceKeyframe { time = i / 12f, value = sprites[index] }).ToArray();
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), frames);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, folder + "/" + name + ".anim");
                var state = machine.AddState(name);
                state.motion = clip;
                state.writeDefaultValues = false;
                return state;
            }
        }

        private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, bool exit)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = exit;
            transition.exitTime = 1;
            transition.duration = .05f;
            transition.hasFixedDuration = true;
            return transition;
        }

        private static void AddCatalogRegion(string name, params string[] ids)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LobbyUnitCatalogData>("Assets/ScriptableObject/UI/LobbyUnitCatalog.asset");
            var so = new SerializedObject(catalog);
            var regions = so.FindProperty("m_Regions");
            SerializedProperty region = null;
            for (int i = 0; i < regions.arraySize; i++)
                if (regions.GetArrayElementAtIndex(i).FindPropertyRelative("m_DisplayName").stringValue == name)
                    region = regions.GetArrayElementAtIndex(i);
            if (region == null)
            {
                int index = regions.arraySize++;
                region = regions.GetArrayElementAtIndex(index);
                region.FindPropertyRelative("m_DisplayName").stringValue = name;
                region.FindPropertyRelative("m_Units").arraySize = 0;
            }
            var units = region.FindPropertyRelative("m_Units");
            foreach (string id in ids)
            {
                UnitData data = AssetDatabase.LoadAssetAtPath<UnitData>(DataRoot + "UnitData_" + id + ".asset");
                bool found = Enumerable.Range(0, units.arraySize).Any(i => units.GetArrayElementAtIndex(i).objectReferenceValue == data);
                if (!found) units.GetArrayElementAtIndex(units.arraySize++).objectReferenceValue = data;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
