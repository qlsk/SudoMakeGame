using System.Collections.Generic;

// 현재 설정으로 option 화면의 줄을 만드는 클래스
public class OptionScreen
{
    // 항목 이름 뒤 값이 시작하는 칸(좁은 화면에는 테두리가 없음)
    private const int ValueColumn = 20;
    private const int CompactValueColumn = 13;

    private const int VolumeBarLength = 10;
    private const double MaxVolume = 100d;

    // 진행도를 초기화하면 사라지는 것과 남는 것
    private const string LostTitle = "사라짐";
    private const string KeptTitle = "남음";

    private const string OnColor = "#3FB950";

    // 맨 위에 그리는 option 글자와 대표 색
    private const string TitleColor = "#A5B1BD";
    private static readonly string[] Art =
    {
        "           _   _",
        "  ___ _ __| |_(_)___ _ _",
        " / _ \\ '_ \\  _| / _ \\ ' \\",
        " \\___/ .__/\\__|_\\___/_||_|",
        "     |_|",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Option, Art, TitleColor);

    // 타건음이 켜졌는지 표시할 글자를 돌려준다
    public static string GetSoundText(OptionSettings settings)
    {
        return settings.IsTypingSoundOn ? "켜짐" : "꺼짐";
    }

    // 마지막으로 그린 뒤 pane의 크기가 그대로인지 확인한다
    public bool HasSameSize(int columns, int rows)
    {
        return _frame.HasSameSize(columns, rows);
    }

    // 설정과 메뉴를 상자로 넣는다(안내가 있으면 맨 아래에 보임)
    public void Build(
        List<string> lines, int columns, int rows, OptionSettings settings, bool isLocal, string message)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("소리");
        string soundColor = settings.IsTypingSoundOn ? OnColor : CostText.DimColor;
        AddItem(1, "타건음", ScreenFrame.Colorize(GetSoundText(settings), soundColor));
        AddItem(2, "볼륨", $"{_frame.BuildBar(settings.Volume / MaxVolume, VolumeBarLength)} {settings.Volume}");

        _frame.AddBorder("게임");
        AddItem(3, isLocal ? "시작 메뉴로" : "로그아웃");
        AddItem(4, "게임 종료");
        AddItem(5, "진행도 초기화");
        _frame.AddBorder();
        if (message.Length > 0)
        {
            lines.Add(message);
        }

        _frame.InsertFittingHeader();
    }

    // 진행도를 초기화하기 전에 사라지는 것과 남는 것을 보인다
    public void BuildResetConfirm(List<string> lines, int columns, int rows)
    {
        _frame.Begin(lines, columns, rows);
        lines.Add("모든 진행을 지웁니다.");
        lines.Add("되돌릴 수 없습니다.");
        _frame.AddBorder(LostTitle, CostText.ShortageColor);
        _frame.AddFramed("재화, 능력치, 업그레이드");
        _frame.AddFramed("배운 지식, AI Agent");
        _frame.AddFramed("포맷 횟수, 포맷 업그레이드");
        _frame.AddFramed("build.log, 찾은 암호 단서");
        _frame.AddBorder(KeptTitle, OnColor);
        _frame.AddFramed("소리 설정, 계정");
        _frame.AddBorder();
        _frame.InsertFittingHeader();
    }

    // 번호, 이름, 현재 값을 넣는다
    private void AddItem(int number, string name, string value = "")
    {
        int column = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        string end = value.Length > 0 ? $"{TerminalColumns.At(column)}{value}" : string.Empty;
        _frame.AddFramed($"{_frame.Accent($"[{number}]")} {name}{end}");
    }
}
