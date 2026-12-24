# 플레이 모드 확인

테스트를 통과한 뒤 실제 화면을 확인할 때 읽는다. Unity 에디터 MCP 도구나 같은 이름의 `unity command`를 쓴다.

| 할 일 | MCP 도구 | CLI |
| --- | --- | --- |
| 시작, 끝 | `editor_playmode_start`, `editor_playmode_stop` | `unity command editor.playmode start`, `stop` |
| C# 실행 | `script_eval` | `unity command script eval` |
| 확인 중에 화면만 보기 | `capture_game_view` | `unity command capture game_view` |
| 콘솔 오류 | `console_get` | `unity command console get --level error` |

사용자가 플레이 중이면 상태를 바꾸는 코드를 실행하지 않는다. 사용자의 진행이 바뀐다.

## 부팅 화면 지나가기

게임을 켜면 부팅 화면이 나오고, 여기서 고르기 전에는 시간이 흐르지 않는다. 상태를 만들기 전에 로컬(`3`)로 시작한다. 불러오기가 끝난 다음 프레임에 셸이 나온다.

로컬로 시작하면 사용자의 로컬 저장 파일을 불러오고 덮어쓴다. 시작하기 전에 `%USERPROFILE%\AppData\LocalLow\qlsk\sudomakegame\save.json`이 있으면 다른 곳에 복사해 두고, 플레이 모드를 끈 뒤 되돌린다. 없었으면 확인하면서 생긴 파일을 지운다.

## 상태 만들기

부팅 화면을 지나간 뒤에 한다. 처음부터 플레이하지 않고, 개발자 패널이 쓰는 `DevActions`와 `GameState`로 필요한 상태를 바로 만든다.

```csharp
var s = GameManager.Instance.State;
var d = new DevActions(s);
s.MarkReadmeRead();
d.UnlockProgram("debug");
d.RaisePaneCapacity();   // 화면 분할을 해금하고 한도를 최대로 늘림
s.Add(ResourceType.Money, 5000000);
return s.PaneCapacity;
```

실행 파일은 다음 프레임에 생긴다. 상태를 만든 코드와 프로그램을 실행하는 코드를 `script_eval` 두 번으로 나눈다.

## 프로그램 실행

포커스가 있는 pane에 명령어를 넣고, 화면 줄을 돌려받아 확인한다.

```csharp
TerminalPane pane = null;
foreach (var p in UnityEngine.Object.FindObjectsByType<TerminalPane>(UnityEngine.FindObjectsSortMode.None))
    if (p.IsFocused) pane = p;
pane.Session.Submit("./bin/debug");
pane.Session.Submit("info bugs");
return string.Join("\n", pane.Session.ScreenLines);
```

`Session.Submit`은 키 입력 경로를 거치지 않는다. 단축키나 타이핑이 바뀌었으면 `runtime_simulate_key`로 실제 키도 눌러 본다.

pane을 나누려면 화면 분할이 해금된 상태에서 Ctrl + T를(에디터는 PC 단축키를 씀) 누른다. 키를 보낼 수 없으면 `TerminalManager`의 비공개 메서드 `AddPane`을 리플렉션으로 부른다.

## 볼 것

- 열이 맞는지, 글자가 pane 밖으로 넘치거나 다음 줄로 밀리지 않는지
- 한글과 영어, 색이 있는 글자가 섞인 줄
- 프로그램을 끝내거나 Ctrl + X로 중단한 뒤 셸로 돌아오는지
- 콘솔 오류 0개

## 스크린샷 제공

사용자가 직접 실행하지 않고도 결과를 볼 수 있게, 확인한 화면을 찍어 마지막 보고에 함께 보여 준다.

1. 장면마다 상태를 만든 뒤 찍는다. 화면은 다음 프레임에 그려지므로 `script_eval`과 같은 호출에서 찍지 않는다.

   ```sh
   S=.claude/skills/build-feature/scripts/screenshots.js
   node $S capture debug bug-list "버그 목록 화면"
   node $S capture debug four-panes "4분할에서 실행한 화면"
   ```

2. 출력된 PNG를 `Read`로 열어 직접 본다. 문제가 있으면 고치고 같은 장면 이름으로 다시 찍는다. 이전 화면은 새 화면으로 바뀐다.
3. 다 찍었으면 페이지를 만든다.

   ```sh
   node $S page debug "debug 실행 화면"
   ```

   - `::orca-visual{...}` 줄이 나오면 최종 보고에 그 줄을 그대로, 코드 블록 밖의 한 줄로 넣는다. 채팅 안에 화면이 바로 보인다.
   - 파일 경로가 나오면(Orca 채팅이 아닌 경우) 보고에 설명과 경로를 적는다.

찍을 장면은 새 기능의 핵심 화면과 결과 화면, 4분할 화면이다. 보통 2~5장이면 충분하다. 전에 찍은 같은 기능의 화면이 `Logs/Screenshots/<기능>`에 남아 있으면, 이번 결과와 섞이지 않게 그 폴더를 지우고 시작한다.

스크린샷은 git이 무시하는 `Logs/Screenshots`에 저장되므로 커밋되지 않는다. `Assets` 안에는 저장하지 않는다. Unity가 에셋으로 가져온다.
