# 유닛 스킬 합의 변경·스탯 랭크·구현 파일 분리

확인일: 2026-10-14. 사용자 지정 작업 순서대로 랭크 시스템 구현 → 기존 유닛 수정 → 기획의 랭크 스킬 전환 → 클래스별 파일 분리를 진행했다. 기존 유닛의 기본 능력치와 사냥꾼·사제·도둑의 스킬 동작은 유지했다.

## 스탯 랭크

| 단계 | -2 | -1 | 0 | +1 | +2 |
|---|---:|---:|---:|---:|---:|
| 배율 | 0.25 | 0.5 | 1 | 1.5 | 2 |

- 최종 단계는 -2~+2에서 제한된다. 고정 능력치 보정과 무기 전환을 먼저 계산하고 해당 결과에 랭크 배율을 적용한다.
- 전투 동안 유지되는 단계와 임시 상태 효과의 단계 기여를 따로 관리한다. 임시 효과가 겹쳐 상한에 도달해도 만료 시 그 효과의 기여만 제거한다. 같은 상태 효과의 재적용은 기존 중첩 규칙에 따라 지속시간을 갱신한다.
- 일반 공격력 단계는 기본 공격과 공격력 계수를 사용하는 스킬에 적용된다. 기본 공격 전용 단계는 기본 공격 계산에만 합산된다. 수녀 +1과 곰의 기본 공격 -1이 함께 있으면 기본 공격은 0단계, 스킬 공격력은 +1단계다. 고정 피해 스킬은 고정 피해를 유지한다.
- 기본 공격 주기 계산에 변경된 공격속도를 사용한다. 이미 진행 중인 공격 대기 시간을 소급해서 변경하지 않는다.
- 전투 종료 시 임시 랭크 상태 효과와 전투 동안 유지되는 단계가 해제된다. 유닛 초기화·풀 재사용 시 단계와 스킬의 실행 상태를 초기화한다.
- 구현: [UnitStatRank.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/UnitStatRank.cs:21), [Unit.cs의 능력치 재계산](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Unit.cs:1397), [StatRankStatusBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Common/StatRankStatusBehavior.cs:13).

## 실제 연결된 유닛 변경

| 유닛 | 적용된 동작 | 연결 에셋 |
|---|---|---|
| 기사 | 전투 시작부터 다음 피해 1회 완전 차단. 발동 후 5초 대기. 기본 공격·스킬 피해 모두 대상이며 연속 타격은 첫 타격만 차단한다. 기절·침묵·에어본 중에도 방어 패시브가 동작한다. 피해 차단은 스킬의 별도 상태 이상을 막지 않는다. | `Unit_Skill/Examples/Skill_Shield.asset` |
| 궁수 | 공격속도 +2단계, 3초. 현재 액티브 시전·시전 시간 0.2초·대기 시간 8초 유지. 같은 효과 재적용 시 단계가 추가로 쌓이지 않는다. | `Unit_Skill/Examples/Skill_AttackSpeedBuff.asset`, `Unit_Effect/Examples/Status_AttackSpeed.asset` |
| 나무꾼 | 범위 고정 피해 28 유지. 방어력 고정값 -4를 방어력 -1단계로 전환. 반복하면 -2단계까지 내려가고 전투 종료·초기화 시 복구된다. | `Unit_Skill/Skill_Felling_Lumberjack.asset` |
| 사냥꾼·사제·도둑 | 현재 구현 유지. 사냥꾼 무기 전환·사제 회복·도둑 3연타 효과 클래스는 파일만 분리했다. | 기존 연결 유지 |
| 대장장이 | 기존 모루 낙하·반경·피해 20 유지. 착지 범위 안의 살아 있는 적에게 기존 기절 에셋의 1.5초 기절 추가. 낙하 중에는 기절하지 않는다. | `Unit_Skill/Skill_Anvil_Drop_Blacksmith.asset`, `Unit_Effect/Examples/Status_Stun.asset` |
| 늑대 | 전투 시작 이벤트에서 즉시 첫 시전. 이후 시전 시작 기준 15초 간격으로 소환. 기존 약 0.583초 시전과 부하 늑대 데이터 유지. 시전 중 경과 시간을 실제로 기록하여 고정 틱 반올림에 따른 주기 누적 지연을 방지한다. 상태 이상·다른 행동·풀 포화로 시전이 불가능하면 공통 재시도 규칙을 따른다. | `Unit_Skill/Planned/SkillData_Wolf.asset` |
| 수녀 | 공격력 고정 +5 → +1단계, 5초. 아군 대상 선택·재적용 규칙 유지. | `Unit_Effect/Planned/Buff_Prayer.asset` |
| 곰 | 기본 공격력 고정 -5 → 기본 공격력 -1단계, 5초. 스킬 공격력은 유지. | `Unit_Effect/Planned/Debuff_Roar.asset` |
| 기병 | 이동속도 고정 +1 → +2단계, 5초. 자연 만료 후 방어력 고정 +2 → +1단계, 5초. 전투 시작 1회 발동 유지. | `Unit_Effect/Planned/Buff_Charge.asset`, `Buff_ChargeGuard.asset` |

위 표의 에셋 경로는 `Assets/ScriptableObject/Unit/` 아래다. 실제 에셋을 갱신했으며 초기 생성 코드도 새 규칙에 맞췄다. 명시적으로 다시 적용할 때는 [UnitSkillRevisionBuilder.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Editor/Unit/UnitSkillRevisionBuilder.cs:19)의 `ApplyRevisions` 또는 `Tools/In The Arena/Apply Agreed Unit Skill Revisions`를 사용한다. 이 명령은 합의된 스킬 설정을 다시 적용하므로 해당 설정을 수동 조정한 뒤에는 의도적으로 실행해야 한다.

## 구현부 위치

공유 효과·타기팅·런타임은 `Assets/Scripts/Unit/Skill/Common`, 유닛 전용 구현은 해당 유닛 이름의 폴더에 둔다. 스킬 관련 85개 타입을 각각 별도 `.cs` 파일로 정리했고 6개 선언 모음 파일을 제거했다. 기존 클래스명·네임스페이스·어셈블리를 유지하여 `SerializeReference` 연결을 보존했다. ScriptableObject·MonoBehaviour의 원래 파일과 필요한 `.meta` GUID는 유지했다.

| 구현 | 실제 코드 |
|---|---|
| 기사 철벽 방어 | [Knight/IronDefenseSkillBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Knight/IronDefenseSkillBehavior.cs:6), [Unit.cs의 HP 감소 전 방어 처리](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Unit.cs:540) |
| 나무꾼 방어력 랭크 감소 | [Lumberjack/DefenseRankReductionSkillEffect.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Lumberjack/DefenseRankReductionSkillEffect.cs:7) |
| 대장장이 모루 효과·착지 판정 | [Blacksmith/AnvilDropSkillEffect.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Blacksmith/AnvilDropSkillEffect.cs:9), [AnvilDrop.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/AnvilDrop.cs:161) |
| 늑대 전투 시작 소환·실제 시전 경과 시간 | [Wolf/SummonWolfSkillBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Wolf/SummonWolfSkillBehavior.cs:15), [Common/SkillRuntime.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Common/SkillRuntime.cs:57) |
| 곰 기본 공격력 랭크 | [Bear/BasicAttackReductionStatusBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Bear/BasicAttackReductionStatusBehavior.cs:13) |
| 기병 이동속도·후속 방어 효과 | [Cavalier/ChargeSpeedStatusBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Cavalier/ChargeSpeedStatusBehavior.cs:14), [Cavalier/CavalierChargeSkillBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Cavalier/CavalierChargeSkillBehavior.cs) |
| 사냥꾼 무기 전환 | [Hunter/HunterWeaponSwitchSkillBehavior.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Hunter/HunterWeaponSwitchSkillBehavior.cs) |
| 도둑 연속 피해 | [Thief/MultiHitDamageSkillEffect.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Thief/MultiHitDamageSkillEffect.cs) |
| 사제 회복 | [Common/HealSkillEffect.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Common/HealSkillEffect.cs) |
| 공유 부모 클래스 | [Common/SkillEffectDefinition.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Common/SkillEffectDefinition.cs), [Common/SkillBehaviorDefinition.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Scripts/Unit/Skill/Common/SkillBehaviorDefinition.cs) |

전체 이동 목록: [split-inventory.json](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/output/unit-skills/split-inventory.json).

## 검증

- 변경 스킬·신규 유닛 스킬의 EditMode 테스트 45개 통과. 랭크 배율·상한·독립적인 효과 만료·무기 전환·초기화·전투 종료 복구·기사 기본/스킬/연속 타격·궁수 만료·나무꾼 반복 적용·모루 착지 기절을 검증했다.
- 파일 분리 및 늑대 주기 보정 후 전체 EditMode 413개: 412 통과, 0 실패, 1 제외. 제외된 테스트는 기존 `PerspectiveLegacy` 9:16 카메라 경계 문제다.
- 21개 유닛 데이터, 26개 스킬 데이터 및 상태 효과·기본 공격 에셋의 타입 연결·유효성 검사 통과.
- PlayMode에서 실제 도둑 시전·궁수 시전·모루 낙하·늑대 AI 자동 시전을 확인했다. 기사: 첫 10 피해 차단 후 11+14 피해 적용, 5초 후 다음 피해 0. 궁수: 0.55 → 1.1 → 0.55. 모루: 착지 전 기절 없음, 착지 피해 20과 기절, 만료 후 해제. 늑대: 0.05 / 15.05 / 30.05초 시전 시작, 소환 3회.
- 위 결과는 구현 완료 시점의 검증 기록이다. 컴파일·PlayMode 콘솔 오류 0. 이후 사용자 요청으로 전용 테스트·미리보기 씬과 임시 실행 결과 JSON을 제거하고 에디터를 Title 씬으로 옮겼다. 정리 목록은 [검증 요소 정리 기록](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/DevLog/2026-10-14-unit-validation-cleanup.md)을 참고한다.

## 위키 영향 검사

최종 변경 파일과 `git diff`를 기준으로 스탯 계산·유닛 스킬·스킬 구현 경로에 사양 영향이 있음을 확인했다. 원래라면 유닛/상태 효과/능력치 시스템 문서, 목록, 변경 이력, 작업 로그 갱신 대상이다. 이 컴퓨터에는 `D:/WIKI/TKB`가 없고 사용자가 앞서 위키를 무시하고 진행하도록 명시적으로 승인했으므로 외부 위키는 변경하지 않았다. 이번 구현 근거와 확인일은 이 문서에 기록했다. 커밋·푸시는 수행하지 않았다.
