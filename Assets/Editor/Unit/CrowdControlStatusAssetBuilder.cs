#if UNITY_EDITOR
using InTheArena.Unit;
using UnityEditor;
using UnityEngine;

namespace InTheArena.Editor.Unit
{
    public static class CrowdControlStatusAssetBuilder
    {
        public const string Root = "Assets/ScriptableObject/Unit/Unit_Effect/Debuff/";

        [MenuItem("Tools/In The Arena/Create Missing Crowd Control Effects")]
        public static void CreateMissing()
        {
            Create("Airborne", "에어본", "공중에 떠 있는 동안 이동·공격·스킬 사용을 중단합니다.", .8f, new AirborneStatusBehavior());
            Create("Blind", "실명", "기본 공격이 빗나갑니다. 스킬 사용과 이동은 유지됩니다.", 2f, new BlindStatusBehavior());
            Create("Root", "속박", "자발적인 이동을 막습니다. 공격·스킬과 강제 이동은 허용됩니다.", 2f, new RootStatusBehavior());
            AssetDatabase.SaveAssets();
        }

        private static void Create(string id, string name, string description, float duration, StatusEffectBehaviorDefinition behavior)
        {
            string path = Root + "Debuff_" + id + ".asset";
            if (AssetDatabase.LoadAssetAtPath<DebuffData>(path) != null) return;
            var data = ScriptableObject.CreateInstance<DebuffData>();
            var so = new SerializedObject(data);
            so.FindProperty("m_EffectName").stringValue = name;
            so.FindProperty("m_Description").stringValue = description;
            so.FindProperty("m_Duration").floatValue = duration;
            so.FindProperty("m_StackType").enumValueIndex = (int)StackType.None;
            so.FindProperty("m_MaxStacks").intValue = 1;
            so.FindProperty("m_Behavior").managedReferenceValue = behavior;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, path);
        }
    }
}
#endif
