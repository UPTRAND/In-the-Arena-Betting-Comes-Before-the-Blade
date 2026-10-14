# 기존 유닛 스킬과 기획서 대조

확인일: 2026-10-13

범위: 기존 10종(기사, 궁수, 마법사, 사제, 왕, 농부, 도둑, 나무꾼, 사냥꾼, 대장장이).
사용자 제공 `C:/Users/pgu51/Downloads/유닛 구상.pptx.pdf` 3~12페이지와 현재
UnitData의 실제 SkillDatas 참조, 연결된 효과 데이터 및 실행 코드를 대조했다.
새로 추가한 10종은 이번 조사 범위에 포함하지 않았다.
기존 수치 차이는 밸런스 테스트 중이라는 사용자 지시를 반영해 기능 차이와 구분한다.
아래는 정적 데이터·코드 조사 결과다. 이번 조사에서 게임 코드나 콘텐츠 데이터는 수정하지 않았다.

## 핵심 기능 차이: 5종

| 유닛 | 기획서 | 현재 구현 | 판정 |
| --- | --- | --- | --- |
| 기사 / 철벽 방어 | 패시브. 피해를 받을 때 1회 전체 무효화. 기본 공격·스킬 모두 적용, 다단 공격은 첫 피해만 차단. 전투 시작 때 사용 가능. | 액티브 자기 시전 0.2초 후, 8초 유지되는 피해 흡수량 40의 보호막 생성. 보호막 잔량만큼 여러 피해를 흡수하고 초과 피해는 체력에 적용. 시작 효과 목록은 비어 있음. | 피해 1회 무효화와 양 기반 보호막은 서로 다른 규칙. 발동 유형도 다름. |
| 궁수 / 속사 | 패시브. 3초 동안 기본 공격 간격 절반. 진행 중 공격에는 적용하지 않고 다음 공격부터 적용. | 액티브 자기 시전 0.2초 후 3초간 공격속도 +0.5를 가산. 현재 기본 공속 0.55→1.05. | 패시브 대신 시전 행동 필요. 배율 2배 대신 상수 가산이므로 공격 간격 절반을 보장하지 않음. 다음 공격부터 적용하는 부분은 일치. |
| 나무꾼 / 벌목 | 적 유닛에게 강한 피해. 범위 공격이나 방어력 감소는 기재되지 않음. | 자신 중심 반경 1.7의 모든 적에게 피해. 전방 제한 없이 후방도 포함. 적의 방어력을 추가로 4 감소. | 범위 공격과 방어력 감소가 추가됨. 감소에 지속시간이 없고 재적용 시 누적, 유닛 재초기화 전까지 유지. |
| 사냥꾼 / 사냥꾼의 무기술 | 거리별 활/단검 전환. 활은 관통 공격, 단검은 사거리 감소·공속 증가. | 거리별 전환과 단검의 사거리 감소·공속 증가는 구현. 활은 HomingProjectileAttackDelivery와 PrimaryDamageAttackEffect만 사용. | 활의 관통 공격 미구현. 새 석궁병의 관통 구현에도 이 기존 활 데이터는 연결되지 않음. |
| 대장장이 / 모루 낙하 | 모루로 기절 효과와 피해 20. | 모루 낙하 후 반경 1.25에 피해 20. AnvilDrop의 적중 경로에 상태 효과 적용 코드가 없음. | 피해·낙하 구현, 기절 연결 없음. 범위 피해는 문서에 명시되지 않은 추가 구성. |

기사의 보호막은 기획서처럼 첫 피해 하나만 차단하지 않는다. 예를 들어 방어력 계산 후
피해가 보호막 잔량보다 크면 초과분이 체력에 적용되고, 작은 피해는 보호막이 소진되기 전까지
여러 번 막을 수 있다. 기획서 설명과 SkillData의 설명 문구는 비슷하지만 실제 효과는 다르다.

궁수의 SkillData 설명은 공격속도 100% 증가지만 실제 설정은 +0.5다.
현재 기본 공속에서는 약 90.9% 증가이고, 다른 공속 버프가 있으면 비율도 달라진다.
이 수치 자체를 변경 대상으로 판단하는 대신, 고정 가산과 배율이라는 규칙 차이로 기록한다.

사냥꾼은 문서에 없는 추가 전환 조건도 있다. 움직이며 근접 범위에 들어간 경우
단검 전환을 차단하고, 다시 활 복귀 거리 1.6 이상 벌어져야 차단을 해제한다.
단검 전환 거리는 1.2다. 이는 거리만으로 전환한다는 설명보다 조건이 더 엄격하다.

## 조건·타이밍 확인 사항: 2종

| 유닛 | 기획서 | 현재 구현 | 판정 |
| --- | --- | --- | --- |
| 사제 / 치유의 빛 | 피해를 입은 아군 한 명 회복. 최대 체력 초과분 버림. | 체력 비율이 85% 이하인 아군 중 가장 낮은 비율의 대상을 선택. 자신도 대상에 포함. 회복 시 최대 체력으로 제한. | 한 명 회복·초과분 버림은 일치. 체력이 85% 초과면 피해를 입어도 새 시전을 시작하지 않는 추가 조건 존재. 자신 포함은 문서가 명시적으로 금지하지 않아 차이로 단정하지 않음. |
| 도둑 / 난도질 | 연속 3번 찌르기, 각각 별도 피해. 스킬 중 다른 행동 불가. | 시전 동안 행동 잠금. 완료 후 같은 Apply 호출의 for문에서 세 피해를 연속 처리. | 세 번의 피해 호출은 별도이므로 핵심은 구현. 타격 간 시간차나 애니메이션 타격 프레임과의 연동은 없음. 시간차 연타를 의도했다면 보완 필요. |

## 핵심 동작 일치: 3종

- 마법사: 발사한 파이어볼이 적중 지점 주변의 적들에게 범위 피해를 준다. 피해/쿨다운 차이는 수치 항목.
- 왕: 음주 시전 중 이동·기본 공격을 제한하고 시전 완료 후 자신을 회복한다. 최대 체력일 때 불필요한 시전을 막는다.
- 농부: 적 한 명에게 깊게 찌르기 피해를 적용한다. 쿨다운 차이는 수치 항목.

문서에 없는 방어력 무시 여부, 공격 사거리, VFX 크기 등을 별도 기능 불일치로 단정하지 않았다.

## 수치 비교 참고: 변경 대상 판단에서 제외

기획서→현재 데이터. 이 표는 현황 기록이며 이전 밸런스 테스트를 되돌리자는 제안이 아니다.

| 유닛 | 피해/회복 | 쿨다운 |
| --- | --- | --- |
| 기사 | 피해 1회 무효화→흡수량 40 (기능 차이) | 5→10초 |
| 궁수 | 공격 간격 절반→공속 +0.5 (기능 차이), 지속시간 3초 일치 | 6→8초 |
| 마법사 | 피해 20→25 | 3→5초 |
| 사제 | 회복 15→27 | 4→6초 |
| 왕 | 회복 50→25 | 7초 일치 |
| 농부 | 피해 30 일치 | 5→9초 |
| 도둑 | 피해 4/5/6→10/11/14 | 7→6초 |
| 나무꾼 | 피해 50→28, 방어력 감소 4 추가 | 15→10초 |
| 사냥꾼 | 문서에 명시 수치 없음 | 없음 일치 |
| 대장장이 | 피해 20 일치 | 8초 일치 |

## 구현 근거

### 공통 실행 경로

1. `Unit.Initialize`(`Unit.cs:279`)가 실제 UnitData.SkillDatas를 읽어 유닛별 SkillRuntime을 만든다.
2. `DecisionSystem.Decide`(`UnitRuntime.cs:86`)가 사용 가능 여부를 검사하고,
   `UnitDecisionAgent`(`UnitDecisionAgent.cs:134`)가 CastSkill 의도를 실행한다.
3. `Unit.TryUseSkill`(`Unit.cs:949`)은 `SkillType.Active`인 스킬만 선택한다.
   `BeginCast`(`Unit.cs:1000`)가 Casting 상태와 타이머를 설정한다.
4. `CompleteCast`(`Unit.cs:1023`)가 시전 완료 때 `SkillRuntime.Execute`(`SkillRuntime.cs:88`)를 호출한다.
5. `SkillRuntime.Execute`는 대상 재검사 뒤 Behavior.Execute 또는 Effects 목록의 Effect.Apply를 실행한다.
   실제 효과 적용에 성공하면 해당 스킬의 쿨다운을 시작한다.
6. Behavior 기반 패시브는 `SkillRuntime.Tick`(`SkillRuntime.cs:40`) 또는
   `HandleTrigger`(`SkillRuntime.cs:172`)로 갱신한다. 기존 사냥꾼은 Tick 경로를 사용한다.

코드 경로는 모두 `Assets/Scripts/Unit/` 기준이다.

### 유닛별 실제 적용 함수

| 유닛 | 실제 구현부 | 코드에서 확인한 처리 |
| --- | --- | --- |
| 기사 | `StatusEffectData.cs:434` ShieldStatusBehavior, 특히 `ModifyIncomingDamage:453` | FloatState에 흡수량 저장. Min(잔량, 피해)만큼 잔량과 피해를 함께 차감. 잔량 소진 때 효과 만료. 최초 피해 전체를 1회 무효화하는 플래그나 분기는 없음. |
| 궁수 | `StatusEffectData.cs:346` StatModifierStatusBehavior.OnApply → `Unit.cs:1174` ApplyStatModifier → `Unit.cs:1367` RecalculateStats | 스탯 구조체를 합계에 가산. 현재 스탯은 기본값+버프합계-디버프합계. 배율 계산이 아님. 다음 기본 공격 시작의 `Unit.cs:714`에서 새 AttackInterval을 사용. |
| 마법사 | `SkillEffectDefinitions.cs:561` SpawnProjectileSkillEffect.Apply → `:602` ApplyImpact → `:637` ApplyTo | 시전 완료에 파이어볼 생성. 도착 지점 반경 2의 적들을 수집해 피해 25 적용. IgnoreDefense를 설정하지 않아 공통 방어 계산 적용. |
| 사제 | `SkillTargetingDefinitions.cs:128` LowestHealthAllySkillTargeting → `SkillEffectDefinitions.cs:269` HealSkillEffect.Apply → `Unit.cs:624` Heal | 시작 때 체력 비율 0.85 이하 중 최저 비율 아군 선정. 회복 27 적용. Min(MaxHp, 현재 체력+회복량)으로 초과 회복 제한. |
| 왕 | `SkillBehaviorDefinitions.cs:12` RequireMissingHealthSkillBehavior.CanExecute → `SkillEffectDefinitions.cs:269` HealSkillEffect.Apply | 자신의 체력이 최대치보다 낮을 때 시전 허용. Self 타기팅. 시전 완료 뒤 회복 25. 일반 공격/이동 차단은 공통 Casting 상태로 처리. |
| 농부 | `SkillEffectDefinitions.cs:125` FixedDamageSkillEffect.Apply | 선택한 적 1명에게 피해 30. IgnoreDefense=true, IsCritical=false. 해당 데이터의 DefenseReduction=0이라 방어력 감소 없음. |
| 도둑 | `SkillEffectDefinitions.cs:68` MultiHitDamageSkillEffect.Apply, `:75` for문 | 배열 10/11/14를 한 호출 안에서 순회하며 ApplyDamage를 각각 호출. 타격 간 대기·예약·타격 애니메이션 이벤트 없음. 대상이 최종 사망하면 이후 타격 중단. |
| 나무꾼 | `SkillTargetingDefinitions.cs:212` AreaSkillTargeting → `SkillEffectDefinitions.cs:125` FixedDamageSkillEffect.Apply → `:169` ApplyDefenseReduction | 자신 중심 반경 1.7의 적 전체에 피해 28. 피해 이후 살아 있는 적에게 ApplyStatModifier(defense=4, isBuff=false). 지속시간 기반 StatusEffect가 아니라 직접 스탯 합계 누적. |
| 사냥꾼 | `SkillBehaviorDefinitions.cs:164` HunterWeaponSwitchSkillBehavior.Tick, `:226` EquipBow, `:249` EquipDagger | 대상 거리/이동 이력에 따라 SetWeaponOverride. 활 실제 전달은 `BasicAttackData.cs:73` HomingProjectileAttackDelivery.TryDeliver, 적중은 `:139` PrimaryDamageAttackEffect.Apply로 주 대상 1명만 처리. |
| 대장장이 | `SkillEffectDefinitions.cs:200` AnvilDropSkillEffect.Apply → `Skill/AnvilDrop.cs:132` AdvanceFall → `:158` ApplyImpact | 시전 완료에 모루 생성. 0.35초 낙하 뒤 반경 1.25의 적들을 수집, 방어 무시 피해 20 적용 후 VFX 요청. ApplyStatusEffect나 기절 호출 없음. |

`UnitActionController.cs:68`의 TryBeginCast가 상태를 Casting으로 바꾸고,
`:37`의 CanStartAction은 Idle/Moving 상태만 허용한다. 그래서 시전 중 기본 공격이 막힌다.
`Unit.cs:1226`의 UpdateMovement는 IsMoving=false면 바로 반환하므로 일반 이동도 멈춘다.

사제의 체력 85% 조건은 시전 **시작 대상 선정**에 적용된다. 완료 때 Revalidate는
아직 피해를 입은 살아 있는 아군인지만 확인하므로, 시전 중 체력이 85%를 넘더라도 최대 체력 미만이면 회복을 완료한다.

조사는 실제 에셋과 실행 코드의 정적 추적이다. 이 조사 과정에서 기존 10종의 Play Mode 재현 실험을 새로 실행한 것은 아니다.

UnitData의 GUID를 실제 에셋 경로로 해석해 아래 연결을 확인했다.

| 유닛 | 연결된 스킬 경로 (`Assets/ScriptableObject/Unit/Unit_Skill/` 기준) |
| --- | --- |
| 기사 | `Examples/Skill_Shield.asset` |
| 궁수 | `Examples/Skill_AttackSpeedBuff.asset` |
| 마법사 | `Skill_Fire_Ball_Wizard.asset` |
| 사제 | `Skill_Heal_Prist.asset` |
| 왕 | `Skill_Kings_Drink.asset` |
| 농부 | `Skill_Deep_Thrust_Peasant.asset` |
| 도둑 | `Skill_Triple_Stab_Thief.asset` |
| 나무꾼 | `Skill_Felling_Lumberjack.asset` |
| 사냥꾼 | `Skill_Stance_Change_Hunter.asset` |
| 대장장이 | `Skill_Anvil_Drop_Blacksmith.asset` |

추가 근거:

- `Assets/ScriptableObject/Unit/Unit_Effect/Examples/Status_Shield.asset`: 흡수량 40, 지속 8초.
- `Assets/ScriptableObject/Unit/Unit_Effect/Examples/Status_AttackSpeed.asset`: 공속 +0.5, 지속 3초.
- `Assets/ScriptableObject/Unit/Unit_Base/UnitData_Archer.asset`: 기본 공속 0.55.
- `Assets/ScriptableObject/Unit/Unit_Attack/BasicAttackData_Hunter_Bow.asset`: 추적 화살, 단일 적중 피해.
- `Assets/Scripts/Unit/StatusEffectData.cs`: ShieldStatusBehavior의 잔량 기반 흡수 및 StatModifierStatusBehavior의 가산.
- `Assets/Scripts/Unit/SkillEffectDefinitions.cs`: MultiHitDamageSkillEffect의 같은 호출 내 3회 처리,
  FixedDamageSkillEffect의 지속시간 없는 방어력 감소, 파이어볼 범위 적중 처리.
- `Assets/Scripts/Unit/SkillTargetingDefinitions.cs`: LowestHealthAllySkillTargeting의 시작 체력 비율 조건.
- `Assets/Scripts/Unit/SkillBehaviorDefinitions.cs`: HunterWeaponSwitchSkillBehavior의 거리/이동 이력 조건.
- `Assets/Scripts/Unit/Skill/AnvilDrop.cs`: 피해만 적용하는 모루 적중 경로.
- `Assets/Scripts/Unit/Unit.cs`, `SkillRuntime.cs`: 액티브 시전·행동 잠금·완료 후 효과 실행.

## 위키 영향

이번에는 조사 기록만 추가했다. 구현·게임 규칙·밸런스·콘텐츠 데이터 변경은 없으므로 위키 사양 갱신은 없다.
구현과 기획의 차이는 위 표에 review 사항으로 기록했다. 위키 경로가 없는 이 컴퓨터에서는
사용자의 기존 생략 지시도 유지한다.
