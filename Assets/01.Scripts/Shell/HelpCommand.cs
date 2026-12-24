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
    };

    // 파일 색 안내(색 이름과 종류는 ls와 같은 색으로 칠함)
    // unzip은 배우기 전에 알려 주지 않도록 압축파일에는 방법을 적지 않음
    private static readonly string[] FileLines =
    {
        "",
        "[파일 색]",
        Paint("흰색      일반 파일 (README.txt)", VirtualFileType.File) + "    cat으로 읽을 수 있습니다",
        Paint("파란색    폴더 (docs/)", VirtualFileType.Directory) + "              cd로 들어갈 수 있습니다",
        Paint("초록색    실행 파일 (bin/code)", VirtualFileType.Executable) + "      ./bin/code 처럼 실행할 수 있습니다",
        Paint("빨간색    압축파일", VirtualFileType.Archive),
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

            AddUsage(command.Usage, command.Description);

            // ls -a는 따로 등록된 명령어가 아니므로 배운 뒤 ls 아래에 넣음
            if (command is LsCommand && _state.HasSkill(SkillType.FileSystem))
            {
                AddUsage("ls -a", "숨김 파일까지 보기");
            }
        }

        // 단축키, 화면 분할(나눌 수 있을 때만), 파일 색 순서로 이어 붙임
        _lines.AddRange(KeyLines);
        if (_state.PaneCapacity > 1)
        {
            _lines.AddRange(PaneShortcuts.Current.HelpLines);
        }

        _lines.AddRange(FileLines);
        session.AppendOutputLines(_lines);
    }

    // 사용법과 설명을 두 칸으로 넣는다(사용법이 칸보다 길어도 최소 한 칸은 띄움)
    private void AddUsage(string usage, string description)
    {
        string padding = new(' ', Math.Max(1, UsageColumnWidth - GetDisplayWidth(usage)));
        _lines.Add($"<noparse>{usage}{padding}</noparse>{description}");
    }

    // ls에서 그 종류의 파일에 쓰는 색을 입힌다
    private static string Paint(string text, VirtualFileType type)
    {
        return new ColoredText(text, LsCommand.GetColor(type)).ToString();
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
