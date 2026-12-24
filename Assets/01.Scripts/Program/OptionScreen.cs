using System.Collections.Generic;

// 현재 설정으로 option 화면의 줄을 만드는 클래스
public class OptionScreen
{
    // 항목 이름 뒤 값이 시작하는 칸(좁은 화면에는 테두리가 없음)
    private const int ValueColumn = 20;
    private const int CompactValueColumn = 16;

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

    // 설정이 켜졌는지 표시할 글자를 돌려준다
    public static string GetSwitchText(bool isOn)
    {
        return isOn ? "켜짐" : "꺼짐";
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
        AddSwitch(1, "타건음", settings.IsTypingSoundOn);
        AddVolume(2, "볼륨", settings.Volume);
        AddVolume(3, "배경음악", settings.MusicVolume);

        _frame.AddBorder("게임");
        AddItem(4, isLocal ? "시작 메뉴로" : "로그아웃");
        AddItem(5, "게임 종료");
        AddItem(6, "진행도 초기화");

        _frame.AddBorder("화면");
        AddSwitch(7, "화면 흔들림", settings.IsScreenShakeOn);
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
        _frame.AddFramed("재화, 스킬, 버그");
        _frame.AddFramed("build.log, 찾은 암호 단서");
        _frame.AddBorder(KeptTitle, OnColor);
        _frame.AddFramed("소리와 화면 설정, 계정");
        _frame.AddBorder();
        _frame.InsertFittingHeader();
    }

    // 켜고 끄는 항목을 넣는다(꺼져 있으면 흐리게)
    private void AddSwitch(int number, string name, bool isOn)
    {
        AddItem(number, name, ScreenFrame.Colorize(GetSwitchText(isOn), isOn ? OnColor : CostText.DimColor));
    }

    // 볼륨을 막대와 숫자로 넣는다
    private void AddVolume(int number, string name, int volume)
    {
        AddItem(number, name, $"{_frame.BuildBar(volume / MaxVolume, VolumeBarLength)} {volume}");
    }

    // 번호, 이름, 현재 값을 넣는다
    private void AddItem(int number, string name, string value = "")
    {
        int column = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        string end = value.Length > 0 ? $"{TerminalColumns.At(column)}{value}" : string.Empty;
        _frame.AddFramed($"{_frame.Accent($"[{number}]")} {name}{end}");
    }
}
