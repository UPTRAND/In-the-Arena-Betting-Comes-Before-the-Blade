#if UNITY_6000_0_OR_NEWER
using System;
using UnityEngine;

namespace InTheArena.Unit
{
    /// <summary>
    /// 한 클래스에서 설정과 동작을 작성하는 스킬 확장점입니다.
    /// 에셋은 원본 설정만 보관하며, CreateRuntime은 유닛별 복사본을 만듭니다.
    /// 가변 실행 필드는 NonSerialized로 선언하고 OnCreated에서 준비합니다.
    /// </summary>
    [Serializable]
    public abstract class SkillBehaviorDefinition
    {
        /// <summary>Targeting 에셋 없이 대상 선택과 재검증을 직접 구현할 때 활성화합니다.</summary>
        public virtual bool UsesCustomTargeting => false;
        public virtual bool CooldownStartsAtCastStart => false;

        public virtual void ModifyIncomingDamage(SkillRuntime runtime, ref DamageContext context) { }

        /// <summary>Unity 직렬화로 설정을 복제하여 리스트와 실행 상태의 공유를 방지합니다.</summary>
        public virtual SkillBehaviorRuntime CreateRuntime()
        {
            string settings = JsonUtility.ToJson(this);
            var instance = (SkillBehaviorDefinition)JsonUtility.FromJson(settings, GetType());

            return new SkillBehaviorRuntime(instance);
        }

        /// <summary>유닛별 행동이 생성될 때 실행 상태나 이벤트 구독을 준비합니다.</summary>
        public virtual void OnCreated(SkillRuntime runtime)
        {
        }

        /// <summary>풀 반환 또는 유닛 파괴 전에 구독과 지연 동작을 해제합니다.</summary>
        public virtual void OnRemoved(SkillRuntime runtime)
        {
        }

        /// <summary>치명타격 직후 최종 사망 전에 동기적으로 처리하는 생존 패시브입니다.</summary>
        public virtual bool TryPreventDeath(SkillRuntime runtime, out float healthRatio)
        {
            healthRatio = 0f;
            return false;
        }

        /// <summary>기본 Targeting을 사용하거나 이 함수에서 직접 대상을 선정합니다.</summary>
        public virtual bool TryResolveTargets(
            SkillRuntime runtime,
            in SkillUseRequest request,
            SkillTargetSet targets)
        {
            if (runtime.Data.Targeting == null)
            {
                return false;
            }

            return runtime.Data.Targeting.TryResolve(runtime.Owner, runtime.Data, request, targets);
        }

        /// <summary>시전 완료 시 대상을 재검사합니다. 직접 타기팅 시 함께 재정의합니다.</summary>
        public virtual bool RevalidateTargets(SkillRuntime runtime, SkillTargetSet targets)
        {
            if (runtime.Data.Targeting == null)
            {
                return false;
            }

            return runtime.Data.Targeting.Revalidate(runtime.Owner, runtime.Data, targets);
        }

        /// <summary>대상 외 추가 실행 조건을 검사합니다. 상태를 변경하지 않습니다.</summary>
        public virtual bool CanExecute(SkillRuntime runtime, Unit owner, SkillTargetSet targets)
        {
            return true;
        }

        /// <summary>시전 완료 시 스킬을 실행하고 실제 적용 결과를 반환합니다.</summary>
        public virtual SkillExecutionResult Execute(in SkillEffectContext context)
        {
            return SkillExecutionResult.NoEffect;
        }

        /// <summary>쿨다운 중에도 주기 동작이나 여러 단계로 진행되는 스킬을 갱신합니다.</summary>
        public virtual void Tick(SkillRuntime runtime, float deltaTime)
        {
        }

        /// <summary>공격·피격·처치·전투 생명주기 이벤트에 반응합니다.</summary>
        public virtual void OnTrigger(SkillRuntime runtime, in SkillTriggerContext context)
        {
        }

        /// <summary>커스텀 스킬이 사용하는 투사체를 전투 준비 단계의 풀 예열에 포함합니다.</summary>
        public virtual void CollectProjectilePrefabs(System.Collections.Generic.List<GameObject> output)
        {
        }
    }
}
#endif
