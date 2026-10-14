# 유닛 구현의 전용 검증 요소 정리

확인일: 2026-10-14. 사용자 요청에 따라 이번 유닛·상태 이상·랭크 작업에서 만든 전용 검증 씬과 코드, 임시 실행 결과를 제거하고 콘텐츠 제작 도구와 기존 공통 회귀 테스트를 유지했다.

## 제거

다음 파일과 대응하는 `.meta`를 제거했다.

- 씬 3개: `Assets/Scenes/CrowdControlPreview.unity`, `PlannedUnitBasePreview.unity`, `PlannedUnitSkillPreview.unity`.
- 미리보기 실행 스크립트 3개: `Assets/Scripts/Unit/CrowdControlPreview.cs`, `PlannedUnitBasePreview.cs`, `PlannedUnitSkillPreview.cs`.
- 미리보기 씬 생성기: `Assets/Editor/Unit/PlannedUnitPreviewSceneBuilder.cs`.
- 이번 작업 전용 테스트 4개: `Assets/Editor/Unit/CrowdControlStatusTests.cs`, `PlannedUnitBaseTests.cs`, `PlannedUnitSkillTests.cs`, `UnitSkillRevisionTests.cs`.

상태 이상·스킬 생성기 안의 미리보기 생성 함수, 씬 경로 상수, 미리보기 열기 메뉴와 씬 API 의존성도 제거했다. 실제 유닛 데이터·스킬·효과·애니메이션을 만드는 부분은 유지했다.

검증 전용 계측 JSON·화면 캡처·프레임 대조 이미지 10개를 `output/status-effects`, `output/unit-audit`, `output/unit-skills`에서 제거했다. 비워진 앞의 두 폴더도 제거했다. 코드 위치를 기록하는 `output/unit-skills/split-inventory.json`과 구현·분석 문서는 유지했다. 총 제거 파일은 `.meta` 포함 32개다.

## 유지한 제작 도구

| 코드 | 용도 |
|---|---|
| [PlannedUnitBaseBuilder.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Editor/Unit/PlannedUnitBaseBuilder.cs:62) | 스프라이트 프레임·슬라이싱, 유닛 프리팹·기본 공격·애니메이터·유닛 데이터 생성과 도감 연결. 유닛 추가 시 제작 패턴을 재사용할 수 있다. |
| [CrowdControlStatusAssetBuilder.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Editor/Unit/CrowdControlStatusAssetBuilder.cs:13) | 누락된 상태 이상 데이터 생성. 기존 데이터의 조정된 수치는 덮어쓰지 않는다. |
| [PlannedUnitSkillBuilder.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Editor/Unit/PlannedUnitSkillBuilder.cs:22) | 누락된 스킬·효과·소환수·관통 기본 공격과 애니메이션 생성, 유닛 연결. 기존 스킬 에셋은 유지한다. |
| [UnitSkillRevisionBuilder.cs](C:/Dev/In-the-Arena-Betting-Comes-Before-the-Blade/Assets/Editor/Unit/UnitSkillRevisionBuilder.cs:18) | 합의된 스킬 설정을 명시적으로 다시 적용하는 편집 도구. 검증 도구가 아니므로 유지했다. 수동으로 밸런스를 조정한 뒤에는 해당 설정을 다시 적용할 의도가 있을 때만 실행한다. |

기존 `SkillSystemTests`, `ExtensibilityRegressionTests`, `UnitRuntimeArchitectureTests`, `TeamUnitSpriteTests` 및 다른 기능의 테스트는 그대로 유지했다. 실제 유닛 스킬·상태 이상·스탯 랭크 런타임과 게임용 프리팹·데이터도 그대로다.

## 확인

- 삭제 대상 GUID의 참조는 삭제한 미리보기 씬 안에서만 발견됐다. 다른 게임 씬·프리팹·에셋과 빌드 씬 목록에는 참조가 없었다.
- 삭제 전 열린 미리보기 씬이 수정되지 않은 상태임을 확인하고 Title 씬으로 전환했다. 정리 후 에디터는 Title 씬의 EditMode 상태다.
- 제거한 타입·씬·테스트 이름이 `Assets`와 `ProjectSettings`에 남아 있지 않다. 생성기를 다시 실행해도 미리보기 씬이 재생성되지 않는다.
- 남긴 유닛 베이스·상태 이상·스킬 생성기를 실제로 재실행했다. 유닛 데이터·도감·프리팹·스프라이트·애니메이터 등 콘텐츠 파일 312개의 SHA-256을 전후 비교하여 변경 0개를 확인했다. 스킬 데이터 유효성 오류 0개.
- 정리 반영 후 컴파일 오류 0개. 남은 전체 EditMode 테스트 334개 중 333 통과, 실패 0개, 기존 `PerspectiveLegacy` 9:16 카메라 경계 테스트 1개 제외. 이전 413개와의 차이는 제거한 전용 테스트의 79개 사례다.
- 과거 검증 기록은 문서에 남기고 폐기된 미리보기 사용 안내와 임시 증거 파일 링크를 수정했다. 이번 정리를 검증하기 위한 새 씬이나 테스트 파일은 만들지 않았다.

## 위키 영향 검사

최종 변경 파일·diff를 기준으로 실제 게임 규칙·유닛 데이터·밸런스·저장·게임 UI 흐름의 변경이 없음을 확인했다. AGENTS.md의 리팩터링·테스트 정리 예외에 해당하므로 위키 갱신 대상이 아니다. `D:/WIKI/TKB`도 이 컴퓨터에 없으며, 기존 사용자의 생략 지시는 유지된다. 커밋·푸시는 수행하지 않았다.
