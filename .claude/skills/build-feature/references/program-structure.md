# 새 프로그램의 구조

`./bin/이름`으로 실행하는 게임 프로그램을 만들 때 읽는다. 이름이 이미 정해져 있으면 `CLAUDE.md`의 용어 표를 따른다.

## 파일 구성

| 역할 | 자리 | 예 |
| --- | --- | --- |
| 규칙, 계산, 구매 | `Game/` | `FormatRules.cs`, `FormatShop.cs` |
| 정적 수치 | `Balance/`, `Assets/11.Data/BalanceData.asset` | `FormatUpgradeBalance.cs` |
| 런타임 상태 | `Game/GameState.cs`와 여기에 딸린 클래스 | `AgentTeam.cs`, `BugTracker.cs` |
| 입력과 명령어 처리 | `Program/OOProgram.cs`(`IProgram`) | `FormatProgram.cs` |
| 화면에 그릴 줄 만들기 | `Program/OOScreen.cs` | `FormatScreen.cs` |
| 테스트 | `Tests/Editor/` | `FormatTests.cs`, `FormatProgramTests.cs` |

경로는 `Assets/01.Scripts` 기준이다. 명령어 처리와 화면을 나누는 이유는, 화면을 고칠 때 규칙을 건드리지 않기 위해서다.

## 등록할 곳

하나라도 빠지면 파일이 보이지 않거나 실행되지 않는다.

1. `Program/ProgramNames.cs`: 실행 파일 이름
2. `Shell/CommandShell.cs`의 `_programs`: 이름과 프로그램 연결
3. `Game/ProgramInstaller.cs`의 `Names`: 해금되면 `bin/`에 파일 생성(해금 순서)
4. `Game/UnlockRules.cs`의 `IsProgramUnlocked`: 해금 조건
5. `Editor/DevActions.cs`의 `UnlockProgram`: 개발자 패널의 해금 버튼(없으면 예외가 남)
6. `GameState`에 상태를 추가했으면 `GameState.Format()`에서 지울지 남길지 정한다. GDD 3.9가 기준이다.

## 화면

- 프로그램 화면은 `session.SetScreen`으로 통째로 그리고, 끝난 뒤 셸에 남길 결과만 `session.AppendOutput`으로 쓴다.
- 열은 공백이 아니라 `TerminalColumns.At(col)`로 맞춘다. 한글은 대체 폰트라 공백으로 맞추면 어긋난다.
- pane 너비는 전체 145열, 절반 71열, 4분할 34열이다. 34열에서도 값이 가장 클 때(예: 999,999,999) 넘치지 않는지 테스트한다.
- 숫자와 시간은 `TerminalFormat`, 비용은 `CostText`, 재화 이름은 `ResourceText`를 쓴다.
- 사용자가 친 글자나 `<`가 들어갈 수 있는 문구는 TMP 태그로 해석되지 않게 처리한다.

## 동작

- 재화 값은 다른 pane에서도 변하므로 `Tick`에서 화면을 갱신한다.
- 되돌릴 수 없는 동작은 잃는 것을 먼저 보여 주고 `yes`를 받아야 실행한다.
- 실패하면 무엇이 얼마나 부족한지 알려 준다.
- `Interrupt`에서는 진행 중인 작업을 GDD 규칙대로 정리한다.
- 이벤트를 부를 때 `이벤트?.Invoke(만들기())`처럼 쓰지 않는다. 구독자가 없으면 `만들기()`도 실행되지 않는다. 먼저 만들고 나서 알린다.
