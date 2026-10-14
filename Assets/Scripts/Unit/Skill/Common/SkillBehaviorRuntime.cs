#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>모든 단일 클래스 스킬에 공통으로 사용하는 실행 어댑터입니다.</summary>
    public class SkillBehaviorRuntime
    {
        protected readonly SkillBehaviorDefinition Definition;

        private SkillRuntime m_Runtime;

        /// <summary>유닛 전용 행동 복사본을 보관합니다. 기존 Runtime 상속도 지원합니다.</summary>
        public SkillBehaviorRuntime(SkillBehaviorDefinition definition)
        {
            Definition = definition;
        }

        /// <summary>소유 런타임을 연결한 후 행동의 초기화를 호출합니다.</summary>
        internal void Bind(SkillRuntime runtime)
        {
            m_Runtime = runtime;
            Definition?.OnCreated(runtime);
        }

        public virtual bool TryPreventDeath(SkillRuntime runtime, out float healthRatio)
            => Definition.TryPreventDeath(runtime, out healthRatio);

        public virtual void ModifyIncomingDamage(SkillRuntime runtime, ref DamageContext context)
            => Definition.ModifyIncomingDamage(runtime, ref context);

        /// <summary>행동이 정의한 대상 선택을 실행합니다.</summary>
        public virtual bool TryResolveTargets(
            SkillRuntime runtime,
            in SkillUseRequest request,
            SkillTargetSet targets)
        {
            return Definition.TryResolveTargets(runtime, request, targets);
        }

        /// <summary>행동이 정의한 시전 완료 대상 검증을 실행합니다.</summary>
        public virtual bool RevalidateTargets(SkillRuntime runtime, SkillTargetSet targets)
        {
            return Definition.RevalidateTargets(runtime, targets);
        }

        /// <summary>실행 전 추가 조건을 전달합니다.</summary>
        public virtual bool CanExecute(SkillRuntime runtime, Unit owner, SkillTargetSet targets)
        {
            return Definition.CanExecute(runtime, owner, targets);
        }

        /// <summary>행동의 실제 스킬 실행 함수를 호출합니다.</summary>
        public virtual SkillExecutionResult Execute(in SkillEffectContext context)
        {
            return Definition.Execute(context);
        }

        /// <summary>고정 간격 갱신을 행동으로 전달합니다.</summary>
        public virtual void Tick(SkillRuntime runtime, float deltaTime)
        {
            Definition?.Tick(runtime, deltaTime);
        }

        /// <summary>전투 이벤트를 행동으로 전달합니다.</summary>
        public virtual void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
            Definition?.OnTrigger(runtime, context);
        }

        /// <summary>소유자가 유효할 때 정리 콜백을 한 번 실행하고 참조를 해제합니다.</summary>
        public virtual void Reset()
        {
            if (m_Runtime == null)
            {
                return;
            }

            SkillRuntime runtime = m_Runtime;
            m_Runtime = null;
            Definition?.OnRemoved(runtime);
        }
    }
}
#endif
