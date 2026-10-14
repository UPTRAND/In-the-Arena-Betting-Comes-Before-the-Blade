#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using InTheArena.MainGame;
using InTheArena.Unit;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace InTheArena.Editor.Unit
{
    public static class PlannedUnitSkillBuilder
    {
        public const string DataRoot = "Assets/ScriptableObject/Unit/Unit_Base/";
        public const string SkillRoot = "Assets/ScriptableObject/Unit/Unit_Skill/Planned/";
        public const string EffectRoot = "Assets/ScriptableObject/Unit/Unit_Effect/Planned/";
        public static readonly string[] Ids = { "Nun", "Miner", "GraveDigger", "Boar", "Deer", "Wolf", "Bear", "Cavalier", "Crossbow", "Prince" };

        [MenuItem("Tools/In The Arena/Create and Connect Planned Unit Skills")]
        public static void CreateAndConnect()
        {
            Folder(SkillRoot.TrimEnd('/'));
            Folder(EffectRoot.TrimEnd('/'));
            var prayer = Status<BuffData>("Prayer", "수녀의 기도", 5, Set(new StatRankStatusBehavior(), "m_Stat", UnitRankStat.AttackPower));
            var roar = Status<DebuffData>("Roar", "울부짖기", 5, new BasicAttackReductionStatusBehavior());
            var guard = Status<BuffData>("ChargeGuard", "돌진 후 방어", 5, Set(new StatRankStatusBehavior(), "m_Stat", UnitRankStat.Defense));
            var charge = Status<BuffData>("Charge", "돌진 속도", 5, Set(new ChargeSpeedStatusBehavior(), "m_DefenseBuff", guard));
            var minion = CreateMinion();
            var piercing = CreatePiercingAttack();
            var ally = new SingleUnitSkillTargeting();
            Set(ally, "m_Relation", SkillTargetRelation.Ally);
            Set(ally, "m_IncludeSelf", false);
            Connect("Nun", Skill("Nun", "수녀의 기도", "아군 한 명의 공격력 +1단계, 5초. 중첩 없이 지속시간 갱신.", 4, 8, .25f, ally, null, Apply(prayer)), 13, 3);
            Connect("Miner", Skill("Miner", "내려찍기", "적 한 명에게 피해 30과 속박 2초.", 1.5f, 6, 8f/12, new SingleUnitSkillTargeting(), null, Damage(30), Apply(Control("Root"))), 21, 8);
            Connect("GraveDigger", Skill("GraveDigger", "땅 파기", "전방 범위의 적들에게 피해 20과 실명 2초.", 1.8f, 8, 8f/12, new ForwardAreaSkillTargeting(), null, Damage(20), Apply(Control("Blind"))), 15, 8);
            Connect("Boar", Skill("Boar", "들이밀기", "적 한 명에게 피해 15와 넉백 1.", 1.5f, 3, 5f/12, new SingleUnitSkillTargeting(), null, Damage(15), new KnockbackSkillEffect()), 11, 5);
            Connect("Deer", Skill("Deer", "들어올리기", "적 한 명에게 피해 30과 에어본 0.8초.", 1.5f, 7, 5f/12, new SingleUnitSkillTargeting(), null, Damage(30), Apply(Control("Airborne"))), 11, 5);
            Connect("Wolf", Skill("Wolf", "늑대 지휘", "전투 시작부터 15초마다 부하 늑대 한 마리를 불러낸다.", 0, 15, 7f/12, new SelfSkillTargeting(), Set(new SummonWolfSkillBehavior(), "m_SummonData", minion)), 24, 7);
            Connect("Bear", Skill("Bear", "울부짖기", "적 한 명의 기본 공격력 -1단계, 5초. 스킬 피해는 유지.", 3.5f, 8, 7f/12, new SingleUnitSkillTargeting(), null, Apply(roar)), 25, 7);
            var chargeBehavior = Set(new CavalierChargeSkillBehavior(), "m_MoveBuff", charge);
            Set(chargeBehavior, "m_DefenseBuff", guard);
            Connect("Cavalier", Passive("Cavalier", "돌진", "전투 시작 1회: 이동속도 +2단계를 5초, 이후 방어력 +1단계를 5초.", chargeBehavior));
            Connect("Crossbow", Passive("Crossbow", "관통 샷", "기본 화살이 직선 경로의 적을 각각 한 번씩 관통 공격.", Set(new EquipPiercingAttackSkillBehavior(), "m_AttackData", piercing)));
            Connect("Prince", Passive("Prince", "리트라이", "치명타격 시 1회 최대 체력의 40%로 부활.", new RetryReviveSkillBehavior()));
            AddAnimation("Prince", "Revive", Enumerable.Range(24, 6).Reverse().ToArray(), 15);
            AssetDatabase.SaveAssets();
            Debug.Log("[PlannedUnitSkillBuilder] Connected all 10 planned unit skills.");
        }

        private static SkillEffectDefinition Damage(float amount) => Set(new FixedDamageSkillEffect(), "m_Damage", amount);
        private static SkillEffectDefinition Apply(StatusEffectData data) => Set(new ApplyStatusEffectSkillEffect(), "m_StatusEffect", data);
        private static DebuffData Control(string id) => AssetDatabase.LoadAssetAtPath<DebuffData>(CrowdControlStatusAssetBuilder.Root + "Debuff_" + id + ".asset")
            ?? throw new InvalidOperationException("Missing control effect: " + id);

        private static SkillData Passive(string id, string name, string description, SkillBehaviorDefinition behavior)
            => CreateSkill(id, name, description, 0, 0, 0, new SelfSkillTargeting(), behavior, passive: true);

        private static SkillData Skill(string id, string name, string description, float range, float cooldown,
            float castTime, SkillTargetingDefinition targeting, SkillBehaviorDefinition behavior,
            params SkillEffectDefinition[] effects)
            => CreateSkill(id, name, description, range, cooldown, castTime, targeting, behavior, effects, false);

        private static SkillData CreateSkill(string id, string name, string description, float range, float cooldown,
            float castTime, SkillTargetingDefinition targeting, SkillBehaviorDefinition behavior,
            SkillEffectDefinition[] effects = null, bool passive = false)
        {
            string path = SkillRoot + "SkillData_" + id + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (existing != null) return existing;
            var data = ScriptableObject.CreateInstance<SkillData>();
            Set(data, "m_SkillName", name);
            Set(data, "m_Description", description);
            Set(data, "m_Icon", Load(id).GetPortrait(Team.Blue));
            Set(data, "m_SkillType", passive ? SkillType.Passive : SkillType.Active);
            Set(data, "m_Range", range);
            Set(data, "m_Cooldown", cooldown);
            Set(data, "m_CastTime", castTime);
            Set(data, "m_Targeting", targeting);
            Set(data, "m_Behavior", behavior);
            Set(data, "m_ExecutionMode", behavior == null ? SkillExecutionMode.EffectsOnly :
                effects == null || effects.Length == 0 ? SkillExecutionMode.BehaviorOnly : SkillExecutionMode.BehaviorThenEffects);
            Set(data, "m_Effects", effects?.ToList() ?? new List<SkillEffectDefinition>());
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static T Status<T>(string id, string name, float duration, StatusEffectBehaviorDefinition behavior) where T : StatusEffectData
        {
            string path = EffectRoot + typeof(T).Name.Replace("Data", "") + "_" + id + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var data = ScriptableObject.CreateInstance<T>();
            Set(data, "m_EffectName", name);
            Set(data, "m_Duration", duration);
            Set(data, "m_StackType", StackType.None);
            Set(data, "m_MaxStacks", 1);
            Set(data, "m_Behavior", behavior);
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static UnitData CreateMinion()
        {
            string path = DataRoot + "UnitData_WolfMinion.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnitData>(path);
            if (existing != null) return existing;
            var data = UnityEngine.Object.Instantiate(Load("Wolf"));
            Set(data, "m_UnitName", "WolfMinion");
            Set(data, "m_DisplayName", "부하 늑대");
            Set(data, "m_Description", "늑대 지휘로 소환되는 부하. 추가 소환 스킬 없음.");
            Set(data, "m_BaseStat", new UnitStat { maxHp = 30, attackPower = 10, defense = 0, moveSpeed = 5, attackSpeed = 1, attackRange = 1 });
            Set(data, "m_SkillDatas", new List<SkillData>());
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static BasicAttackData CreatePiercingAttack()
        {
            const string path = "Assets/ScriptableObject/Unit/Unit_Attack/BasicAttackData_CrossbowPiercing.asset";
            var existing = AssetDatabase.LoadAssetAtPath<BasicAttackData>(path);
            if (existing != null) return existing;
            var data = ScriptableObject.CreateInstance<BasicAttackData>();
            var delivery = Set(new PiercingProjectileAttackDelivery(), "m_ProjectileData",
                AssetDatabase.LoadAssetAtPath<ProjectileData>("Assets/ScriptableObject/Unit/Unit_Attack/ProjectileData_Arrow.asset"));
            BasicAttackData source = Load("Crossbow").BasicAttackData;
            data.ConfigureForEditor(source.AttackPowerMultiplier, source.CriticalChance, source.FailureRetryDelay, delivery, new PrimaryDamageAttackEffect());
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        private static void Connect(string id, SkillData skill, int start = 0, int count = 0)
        {
            UnitData data = Load(id);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_SkillDatas");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == skill) found = true;
            if (!found)
            {
                int index = list.arraySize++;
                list.GetArrayElementAtIndex(index).objectReferenceValue = skill;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (count > 0) AddAnimation(id, "Skill", Enumerable.Range(start, count).ToArray(), 12);
        }

        private static void AddAnimation(string id, string name, int[] indices, int fps)
        {
            var controller = Load(id).UnitPrefab.GetComponent<Animator>().runtimeAnimatorController as AnimatorController;
            var machine = controller.layers[0].stateMachine;
            if (machine.states.Any(s => s.state.name == name)) return;
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(Load(id).GetPortrait(Team.Blue)))
                .OfType<Sprite>().OrderBy(s => int.Parse(s.name[(s.name.LastIndexOf('_') + 1)..])).ToArray();
            string path = "Assets/Animator/Unit/" + id + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = name, frameRate = fps };
                var keys = indices.Select((n, i) => new ObjectReferenceKeyframe { time = i / (float)fps, value = sprites[n] }).ToList();
                keys.Add(new ObjectReferenceKeyframe { time = indices.Length / (float)fps, value = sprites[indices.Last()] });
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
                AssetDatabase.CreateAsset(clip, path);
            }
            var state = machine.AddState(name);
            state.motion = clip;
            state.writeDefaultValues = false;
            var transition = state.AddTransition(machine.defaultState);
            transition.hasExitTime = true;
            transition.exitTime = 1;
            transition.duration = .05f;
            transition.hasFixedDuration = true;
            EditorUtility.SetDirty(controller);
        }

        public static UnitData Load(string id) => AssetDatabase.LoadAssetAtPath<UnitData>(DataRoot + "UnitData_" + id + ".asset")
            ?? throw new InvalidOperationException("Missing unit: " + id);

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            Folder(path[..slash]);
            AssetDatabase.CreateFolder(path[..slash], path[(slash + 1)..]);
        }

        private static T Set<T>(T target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                return target;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }
    }
}
#endif
