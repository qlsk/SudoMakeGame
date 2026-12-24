using System;
using System.Collections.Generic;

// 사용할 수 있는 명령어와 단축키, 파일 색의 뜻을 출력하는 명령어(Docs/GDD.md 9장 원문)
public class HelpCommand : ICommand
{
    // 단축키 목록과 같은 칸 너비
    private const int UsageColumnWidth = 18;

    // 한글 음절 범위(한 글자가 2칸을 차지)
    private const char HangulFirst = '가';
    private const char HangulLast = '힣';

    // 명령어 목록 아래에 붙는 단축키 안내
    private static readonly string[] KeyLines =
    {
        "",
        "[입력]",
        "Tab               명령어, 파일 이름 자동 완성",
        "↑ / ↓             이전에 입력한 명령어 불러오기",
        "Ctrl + U          입력 중인 줄 지우기",
        "Ctrl + L          화면 지우기",
        "PgUp / PgDn       화면 위아래로 스크롤",
        "",
        "[실행 제어]",
        "Ctrl + X          실행 중인 프로그램 중단",
        "",
        "[붙여넣기]",
        "Ctrl + V          붙여넣기",
    };

    // 화면 분할 안내(화면을 나눌 수 있게 된 뒤에만 표시)
    private static readonly string[] PaneLines =
    {
        "",
        "[화면 분할]",
        "Ctrl + T          화면 추가",
        "Ctrl + W          현재 화면 닫기",
        "Ctrl + Tab        다음 화면으로 이동",
        "Ctrl + Shift + Tab  이전 화면으로 이동",
    };

    // 파일 색 안내(unzip은 배우기 전에 알려 주지 않도록 압축파일에는 방법을 적지 않음)
    private static readonly string[] FileLines =
    {
        "",
        "[파일 색]",
        "흰색      일반 파일 (README.txt)    cat으로 읽을 수 있습니다",
        "파란색    폴더 (docs/)              cd로 들어갈 수 있습니다",
        "초록색    실행 파일 (bin/code)      ./bin/code 처럼 실행할 수 있습니다",
        "하늘색    바로가기",
        "빨간색    압축파일",
        "보라색    이미지, 미디어",
        "",
        "※ 모든 파일이 눈에 보이는 것은 아닙니다.",
    };

    // 출력할 줄을 모을 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private readonly CommandShell _shell;
    private readonly GameState _state;

    public string Name => "help";
    public string Usage => "help";
    public string Description => "사용 가능한 명령어와 단축키 보기";

    public HelpCommand(CommandShell shell, GameState state)
    {
        _shell = shell;
        _state = state;
    }

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 쓸 수 있는 명령어를 사용법과 설명 두 칸으로 넣음(사용법의 <폴더>가 태그로 처리되지 않게 함)
        _lines.Clear();
        _lines.Add("[기본 명령어]");
        foreach (ICommand command in _shell.Commands)
        {
            // 최종 명령어는 design_note.txt에서 알려 주므로 넣지 않음
            if (!_shell.IsAvailable(command) || command is SudoCommand)
            {
                continue;
            }

            // 사용법이 칸보다 길어도 최소 한 칸은 띄움
            string padding = new(' ', Math.Max(1, UsageColumnWidth - GetDisplayWidth(command.Usage)));
            _lines.Add($"<noparse>{command.Usage}{padding}</noparse>{command.Description}");
        }

        // 단축키, 화면 분할(나눌 수 있을 때만), 파일 색 순서로 이어 붙임
        _lines.AddRange(KeyLines);
        if (_state.PaneCapacity > 1)
        {
            _lines.AddRange(PaneLines);
        }

        _lines.AddRange(FileLines);
        session.AppendOutputLines(_lines);
    }

    // 화면에서 차지하는 칸 수를 센다(한글은 2칸, 나머지는 1칸)
    private static int GetDisplayWidth(string text)
    {
        int width = 0;
        foreach (char c in text)
        {
            width += c >= HangulFirst && c <= HangulLast ? 2 : 1;
        }

        return width;
    }
}
