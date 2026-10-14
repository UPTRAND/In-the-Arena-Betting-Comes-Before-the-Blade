#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace InTheArena.Unit
{
    public abstract class StatusEffectData : ScriptableObject
    {
        [SerializeField] private string m_EffectName;
        [SerializeField, TextArea(2, 3)] private string m_Description;
        [SerializeField] private Sprite m_Icon;
        [SerializeField, Min(0f)] private float m_Duration = 1f;
        [SerializeField] private StackType m_StackType = StackType.Duration;
        [SerializeField, Min(1)] private int m_MaxStacks = 1;
        [SerializeReference, SubclassSelector] private StatusEffectBehaviorDefinition m_Behavior;

        public string EffectName => m_EffectName;
        public string Description => m_Description;
        public Sprite Icon => m_Icon;
        public float Duration => Mathf.Max(0f, m_Duration);
        public StackType StackType => m_StackType;
        public int MaxStacks => Mathf.Max(1, m_MaxStacks);
        public StatusEffectBehaviorDefinition Behavior => m_Behavior;
        public abstract StatusEffectType EffectType { get; }
    }
}
#endif
