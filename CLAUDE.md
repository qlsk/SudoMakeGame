# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 게임

터미널 화면 하나에서 게임을 개발하는 PC용 2D 증분(incremental) 게임이다. `code`에서 키를 눌러 코드를 쓰고, `build`로 빌드하고, `release`로 배포해 번 재화로 학습(`learn`)과 업그레이드(`upgrade`)를 산다. 최종 목표는 관리자 암호를 찾아 `sudo make game`을 실행하는 것이다.

- 기획 문서: `Docs/GDD.md`. 기능, 수치, 해금 조건은 이 문서를 기준으로 한다.
- Unity `6000.3.22f1`, URP 2D Renderer(`Assets/15.Settings/UniversalRP.asset`, `Renderer2D.asset`).
- 씬은 `Assets/00.Scenes/GameScene.unity` 하나이며 빌드 설정에 등록된 씬도 이것 하나다.
- 화면은 가로 1920×1080 기준이다(Player 기본 해상도, `TerminalCanvas`의 Canvas Scaler 기준 해상도).

## 범위

- 만드는 것: `Docs/GDD.md`에 적힌 프로그램(`option`, `code`, `stats`, `build`, `release`, `learn`, `upgrade`, `debug`, `ai`, `format`), 재화와 능력치, 해금 흐름, 관리자 암호 퍼즐과 엔딩.
- 만들지 않는 것: GDD의 "보류한 아이디어"(배포 후 버그 리포트).
- 버전(찍먹용·푹먹용)을 나누지 않는다. 밸런스 데이터(ScriptableObject)는 하나만 둔다.
- 요청에 없는 기능은 추가하지 않는다.

## 용어

기획의 용어는 GDD를 따른다. 게임 프로그램은 역할이 바로 드러나는 영어 이름을 쓴다. 터미널 기본 명령어(`ls`, `cd`, `cat` 등), 암호 탐색 명령어(`ls -a`, `unzip`, `grep`), 최종 명령어 `sudo make game`은 실제 리눅스 명령어 그대로다.

| 기획의 말 | 게임 속 이름 |
| --- | --- |
| 코드 작성 | `code` |
| 재화·능력치 확인 | `stats` |
| 빌드 | `build` |
| 배포 | `release` |
| 학습(1회성) | `learn` |
| 업그레이드(다회성) | `upgrade` |
| 디버거 | `debug` |
| AI 자동화 | `ai` |
| 포맷 | `format` |
| 설정 | `option` |
## 파일 자리

- `Assets` 아래 폴더는 번호 접두사로 정리되어 있다(`00.Scenes`, `01.Scripts`, `02.Prefabs`, `03.Sprites`, … `15.Settings`, `16.Editors`, `19.ThirdParty`). 새 에셋은 용도에 맞는 기존 번호 폴더에 둔다. 스크립트는 `Assets/01.Scripts`, 밸런스 데이터는 `Assets/11.Data`에 둔다.
- Supabase 테이블과 정책은 `supabase/migrations`의 SQL로 관리한다. 접속 주소와 publishable 키는 `Assets/15.Settings/SupabaseSettings.asset`에 넣는다. secret(service_role) 키는 저장소와 게임에 절대 넣지 않는다.
- 서드파티 에셋은 `Assets/19.ThirdParty`에 둔다(예: `19.ThirdParty/TextMesh Pro`). 예외로 DOTween(무료 1.3.045)은 `Assets/Plugins/Demigiant`, 설정은 `Assets/Resources/DOTweenSettings.asset`에 있다.
- 폰트나 이미지를 추가할 때는 라이선스와 출처 파일을 같은 위치의 `Licenses/` 폴더에 함께 넣는다(예: `Assets/12.Fonts/Licenses`, `Assets/03.Sprites/WindowButtons/Licenses`).
- `GameScene`의 루트 오브젝트는 역할별 그룹이다: `Environment`(`Main Camera`, `Global Light 2D`), `--- Manager ---`(`GameManager`, `SaveManager`, `TerminalManager`, `InputHandler`, `SoundManager`), `--- UI ---`(`TerminalCanvas` 프리팹 인스턴스, `EventSystem`). 새 오브젝트는 맞는 그룹 아래에 둔다.
- Unity가 생성한 파일과 폴더(`*.csproj`, `*.sln`, `Library`, `Temp`, `Logs`, `obj`, `UserSettings`)는 손으로 고치지 않는다. 씬·프리팹 수정과 에셋 이동·이름 변경은 Unity Editor에서 하고, `.meta` 파일은 에셋과 함께 관리해 GUID 참조가 깨지지 않게 한다.

## UI

- 터미널 화면은 `Assets/02.Prefabs/TerminalCanvas.prefab`이다. 자식 구성: `Window` 아래 `TitleBar`(`Icon`, `Title`, `WindowButtons`의 `Minimize`/`Maximize`/`Close`), `Body`(`Output`, `InputLine`의 `Prompt`/`Input`).
- 탭 바는 두지 않는다. 동시 작업은 tmux식 화면 분할(pane)로 하며, `Body` 안에 pane을 최대 6개까지 띄운다. 규칙은 `Docs/GDD.md` 2장에 있다.
- 이 프리팹과 자식 이름을 그대로 사용한다. 코드로 UI를 새로 만들지 않는다.
- uGUI와 TextMeshPro를 사용한다. 폰트는 `Assets/12.Fonts`의 `CascadiaMono SDF`이고, 한글은 대체 폰트로 등록된 `D2Coding SDF`가 맡는다. 기본 TMP 글꼴은 쓰지 않는다.
- 트윈 연출은 DOTween을 쓴다.

## 입력

- 신형 Input System(`com.unity.inputsystem`) API를 쓴다. `UnityEngine.Input` 클래스(`Input.GetKeyDown` 등)는 쓰지 않는다.
- 액션 파일은 `Assets/15.Settings/InputSystem_Actions.inputactions`다. `EventSystem`에는 `InputSystemUIInputModule`이 붙어 있다.
- 터미널 단축키는 bash 방식이다. 예외로 Ctrl + C는 복사, Ctrl + X는 실행 중인 프로그램 중단이다. 화면 분할 단축키는 Ctrl + T(추가), Ctrl + W(닫기), Ctrl + Tab(다음 pane), Ctrl + Shift + Tab(이전 pane)이다. PgUp / PgDn은 출력 스크롤이다. 전체 목록은 `Docs/GDD.md`의 README.txt 원문에 있다.

## 코드 규칙

Microsoft .NET 코딩 컨벤션을 따른다. `.editorconfig`는 `Assets/01.Scripts/**.cs`에만 적용되고, Unity가 생성한 코드와 외부 에셋 코드는 대상이 아니다.

| 대상 | 규칙 | 예 |
| --- | --- | --- |
| 클래스·구조체·열거형·메서드·프로퍼티·이벤트 | PascalCase | `TakeDamage`, `CurrentHealth` |
| private 필드 | `_camelCase` | `_moveSpeed` |
| 매개변수·지역 변수 | camelCase | `targetPosition` |
| private const·private static readonly | PascalCase | `MaxHealth` |
| 인터페이스 | `I` + PascalCase | `IDamageable` |
| 들여쓰기 | 공백 4칸 | |
| 중괄호 | 새 줄에서 연다(Allman) | |

- 한 줄짜리 제어문은 중괄호를 생략할 수 있고, 여러 줄이면 중괄호를 쓴다.
- 인터페이스 멤버를 제외한 모든 멤버에 접근 제한자를 적는다. `Awake`, `Update` 같은 Unity 메서드에도 `private`을 적는다.
- 인스펙터로 내보낼 필드는 `[SerializeField] private _camelCase`로 쓴다. public 필드를 쓰지 않는다.
- 코드에 한국어 주석을 단다. 클래스 위에 무엇을 하는 클래스인지 한 줄, 메서드 안에는 단계마다 한 줄을 적는다.
- C# 코드를 작성하거나 리뷰할 때 `Docs/CodeReviewGuide.md`(중요도 분류, 생명주기, 직렬화/에셋 참조, 성능, 오탐 방지 규칙)를 참고한다.

## 명령

pre-commit 훅(`.husky/pre-commit`)이 실행하는 포맷 검사다. 프로젝트 루트에서 실행하며, 파일을 수정하지 않고 검사만 한다.

```sh
dotnet format sudomakegame.sln --verify-no-changes --severity warn --include Assets/01.Scripts/
```

- 훅의 솔루션 이름은 소문자 `sudomakegame.sln`이고 실제 파일은 `SudoMakeGame.sln`이다. 대소문자를 구분하지 않는 Windows에서는 그대로 동작한다.

## 커밋 규칙

`.husky/commit-msg`가 검사하는 형식이다. 훅은 Husky.Net(`dotnet-tools.json`의 로컬 도구 `husky`)으로 관리한다.

```
<type>[!]: <description>

<최소 한 줄 이상의 세부 메시지>
```

- 기본 타입: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, `revert`
- 게임 개발 타입: `gameplay`, `asset`, `level`, `balance`, `ui`, `audio`, `vfx`, `anim`, `content`
- 제목과 본문 사이에 빈 줄이 있어야 하고, 본문은 필수다. 커밋 메시지는 한국어로 쓴다.

## CI: Gemini 코드 리뷰

- `.github/workflows/gemini-commit-review.yml`: `main`에 Push된 변경 중 `Assets/01.Scripts/**/*.cs`가 바뀌었을 때만 실행된다. Gemini가 diff를 리뷰하고 결과를 커밋 코멘트로 남긴다.
- 리뷰 기준은 `GEMINI.md`와 `Docs/CodeReviewGuide.md`다.

## 작업 방식

- 요청받은 범위 밖의 파일을 고치지 않는다.
- 코드를 고친 뒤에는 Unity Console에 컴파일 오류가 없는지 확인한다.
