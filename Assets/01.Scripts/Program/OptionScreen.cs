using System;
using System.Collections.Generic;

// 현재 설정으로 option 화면의 줄을 만드는 클래스
public class OptionScreen
{
    // 항목 이름 뒤 값이 시작하는 칸(좁은 화면에는 테두리가 없음)
    private const int ValueColumn = 20;
    private const int CompactValueColumn = 16;

    // 줄 앞의 선택 표시(폭을 맞춰야 하므로 고르지 않은 줄은 빈칸)
    private const string SelectedMark = "> ";
    private const string EmptyMark = "  ";

    private const int VolumeBarLength = 10;
    private const double MaxVolume = 100d;

    // 진행도를 초기화하거나 계정의 진행을 덮어쓰면 사라지는 것과 남는 것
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

    // 지금 고른 항목
    public OptionItem Selected { get; private set; } = OptionItem.TypingSound;

    // 고른 항목을 위(-1)나 아래(1)로 옮긴다(상자와 상관없이 보이는 순서대로, 처음과 끝에서 멈춤)
    public void MoveSelection(int direction)
    {
        Selected = (OptionItem)Math.Clamp(
            (int)Selected + direction, (int)OptionItem.TypingSound, (int)OptionItem.ScreenShake);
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
        AddSwitch(OptionItem.TypingSound, "타건음", settings.IsTypingSoundOn);
        AddVolume(OptionItem.Volume, "볼륨", settings.Volume);
        AddVolume(OptionItem.MusicVolume, "배경음악", settings.MusicVolume);

        _frame.AddBorder("게임");
        AddItem(
            OptionItem.Sync,
            "동기화",
            isLocal ? string.Empty : ScreenFrame.Colorize("로컬 전용", CostText.DimColor));
        AddItem(OptionItem.Logout, isLocal ? "시작 메뉴로" : "로그아웃");
        AddItem(OptionItem.Quit, "게임 종료");
        AddItem(OptionItem.Reset, "진행도 초기화");

        _frame.AddBorder("화면");
        AddSwitch(OptionItem.ScreenShake, "화면 흔들림", settings.IsScreenShakeOn);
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

    // 로컬 진행을 계정으로 옮기기 전에 어느 계정인지와 사라지는 것, 남는 것을 보인다
    public void BuildSyncConfirm(List<string> lines, int columns, int rows, string id, bool hasProgress)
    {
        _frame.Begin(lines, columns, rows);
        lines.Add("로컬 진행을 계정으로 옮깁니다.");
        lines.Add("이제부터 계정에 저장합니다.");
        if (hasProgress)
        {
            _frame.AddBorder(LostTitle, CostText.ShortageColor);
            _frame.AddFramed("계정에 있던 진행 (복구 불가)");
        }

        _frame.AddBorder("계정");
        _frame.AddFramed($"<noparse>{id}</noparse>");
        _frame.AddBorder(KeptTitle, OnColor);
        _frame.AddFramed("이 PC의 로컬 진행");
        _frame.AddBorder();
        _frame.InsertFittingHeader();
    }

    // 켜고 끄는 항목을 넣는다(꺼져 있으면 흐리게)
    private void AddSwitch(OptionItem item, string name, bool isOn)
    {
        AddItem(item, name, ScreenFrame.Colorize(isOn ? "켜짐" : "꺼짐", isOn ? OnColor : CostText.DimColor));
    }

    // 볼륨을 막대와 숫자로 넣는다
    private void AddVolume(OptionItem item, string name, int volume)
    {
        AddItem(item, name, $"{_frame.BuildBar(volume / MaxVolume, VolumeBarLength)} {volume}");
    }

    // 선택 표시, 이름, 현재 값을 넣는다
    private void AddItem(OptionItem item, string name, string value = "")
    {
        int column = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        string end = value.Length > 0 ? $"{TerminalColumns.At(column)}{value}" : string.Empty;
        string mark = item == Selected ? _frame.Accent(SelectedMark) : EmptyMark;
        _frame.AddFramed($"{mark}{name}{end}");
    }
}
