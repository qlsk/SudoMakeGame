# 플레이 모드 확인

테스트를 통과한 뒤 실제 화면을 확인할 때 읽는다. Unity 에디터 MCP 도구나 같은 이름의 `unity command`를 쓴다.

| 할 일 | MCP 도구 | CLI |
| --- | --- | --- |
| 시작, 끝 | `editor_playmode_start`, `editor_playmode_stop` | `unity command editor.playmode start`, `stop` |
| C# 실행 | `script_eval` | `unity command script eval` |
| 화면 캡처 | `capture_game_view` | `unity command capture game_view` |
| 콘솔 오류 | `console_get` | `unity command console get --level error` |

사용자가 플레이 중이면 상태를 바꾸는 코드를 실행하지 않는다. 사용자의 진행이 바뀐다.

## 상태 만들기

처음부터 플레이하지 않고, 개발자 패널이 쓰는 `DevActions`와 `GameState`로 필요한 상태를 바로 만든다.

```csharp
var s = GameManager.Instance.State;
var d = new DevActions(s);
s.MarkReadmeRead();
d.UnlockProgram("format");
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
pane.Session.Submit("./format");
pane.Session.Submit("format");
return string.Join("\n", pane.Session.ScreenLines);
```

`Session.Submit`은 키 입력 경로를 거치지 않는다. 단축키나 타이핑이 바뀌었으면 `runtime_simulate_key`로 실제 키도 눌러 본다.

pane을 나누려면 화면 분할이 해금된 상태에서 Ctrl + T를 누른다. 키를 보낼 수 없으면 `TerminalManager`의 비공개 메서드 `AddPane`을 리플렉션으로 부른다.

## 볼 것

- 열이 맞는지, 글자가 pane 밖으로 넘치거나 다음 줄로 밀리지 않는지
- 한글과 영어, 색이 있는 글자가 섞인 줄
- 프로그램을 끝내거나 Ctrl + X로 중단한 뒤 셸로 돌아오는지
- 콘솔 오류 0개

글자가 작아 읽기 어려우면 캡처를 1920×1080으로 다시 찍는다.
