#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using InTheArena.Unit;
using UnityEditor;
using UnityEngine;

namespace InTheArena.Editor.Unit
{
    /// <summary>Applies the agreed skill revisions without changing base balance values.</summary>
    public static class UnitSkillRevisionBuilder
    {
        private const string Root = "Assets/ScriptableObject/Unit/";

        [MenuItem("Tools/In The Arena/Apply Agreed Unit Skill Revisions")]
        public static void ApplyRevisions()
        {
            SkillData knight = Skill("Examples/Skill_Shield");
            Set(knight, "m_SkillType", SkillType.Passive);
            Set(knight, "m_ExecutionMode", SkillExecutionMode.BehaviorOnly);
            Set(knight, "m_Behavior", new IronDefenseSkillBehavior());
            Set(knight, "m_Effects", new List<SkillEffectDefinition>());
            Set(knight, "m_Cooldown", 5f);
            Set(knight, "m_CastTime", 0f);
            Describe(knight, "다음 피해 1회를 완전히 막는다. 전투 시작부터 준비되며 발동 후 5초 재사용 대기.");

            RankStatus("Examples/Status_AttackSpeed", UnitRankStat.AttackSpeed, 2);
            Describe(Skill("Examples/Skill_AttackSpeedBuff"), "3초 동안 공격속도가 2단계 상승한다.");
            SkillData lumberjack = Skill("Skill_Felling_Lumberjack");
            foreach (FixedDamageSkillEffect damage in lumberjack.Effects.OfType<FixedDamageSkillEffect>())
                Set(damage, "m_DefenseReduction", 0f);
            var effects = lumberjack.Effects.ToList();
            effects.RemoveAll(e => e is DefenseRankReductionSkillEffect);
            effects.Add(new DefenseRankReductionSkillEffect());
            Set(lumberjack, "m_Effects", effects);
            Describe(lumberjack, "주변 적에게 28 피해를 주고 방어력을 1단계 낮춘다. 전투 동안 유지되며 최저 -2단계.");

            SkillData blacksmith = Skill("Skill_Anvil_Drop_Blacksmith");
            DebuffData stun = Load<DebuffData>("Unit_Effect/Examples/Status_Stun");
            foreach (AnvilDropSkillEffect effect in blacksmith.Effects.OfType<AnvilDropSkillEffect>())
                Set(effect, "m_ImpactStatus", stun);
            Describe(blacksmith, "모루가 떨어진 위치의 적에게 20 피해를 주고 1.5초 동안 기절시킨다.");

            RankStatus("Planned/Buff_Prayer", UnitRankStat.AttackPower, 1);
            RankStatus("Planned/Buff_ChargeGuard", UnitRankStat.Defense, 1);
            StatusEffectData roar = Load<StatusEffectData>("Unit_Effect/Planned/Debuff_Roar");
            Set(roar, "m_Behavior", new BasicAttackReductionStatusBehavior());
            StatusEffectData charge = Load<StatusEffectData>("Unit_Effect/Planned/Buff_Charge");
            var chargeBehavior = new ChargeSpeedStatusBehavior();
            Set(chargeBehavior, "m_DefenseBuff", Load<StatusEffectData>("Unit_Effect/Planned/Buff_ChargeGuard"));
            Set(charge, "m_Behavior", chargeBehavior);
            Describe(Skill("Planned/SkillData_Nun"), "아군 한 명의 공격력 +1단계, 5초. 중첩 없이 지속시간 갱신.");
            Describe(Skill("Planned/SkillData_Bear"), "적 한 명의 기본 공격력 -1단계, 5초. 스킬 피해는 유지.");
            Describe(Skill("Planned/SkillData_Cavalier"), "전투 시작 1회: 이동속도 +2단계를 5초, 이후 방어력 +1단계를 5초.");
            SkillData wolf = Skill("Planned/SkillData_Wolf");
            Set(wolf, "m_Cooldown", 15f);
            Describe(wolf, "전투 시작부터 15초마다 부하 늑대 한 마리를 불러낸다.");
            AssetDatabase.SaveAssets();
            Debug.Log("[UnitSkillRevisionBuilder] Rank skills, Iron Defense, anvil stun and wolf cadence updated.");
        }

        private static void RankStatus(string path, UnitRankStat stat, int stages)
        {
            var behavior = new StatRankStatusBehavior();
            Set(behavior, "m_Stat", stat);
            Set(behavior, "m_Stages", stages);
            Set(Load<StatusEffectData>("Unit_Effect/" + path), "m_Behavior", behavior);
        }
        private static SkillData Skill(string path) => Load<SkillData>("Unit_Skill/" + path);
        private static T Load<T>(string path) where T : UnityEngine.Object
            => AssetDatabase.LoadAssetAtPath<T>(Root + path + ".asset")
                ?? throw new InvalidOperationException("Missing revision asset: " + path);
        private static void Describe(SkillData data, string description) => Set(data, "m_Description", description);
        private static void Set(object target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                if (target is UnityEngine.Object asset) EditorUtility.SetDirty(asset);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }
    }
}
#endif
