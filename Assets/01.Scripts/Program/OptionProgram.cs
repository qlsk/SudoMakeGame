using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 타건음, 볼륨, 로그아웃, 게임 종료를 번호로 고르는 설정 프로그램(GDD 3.10)
public class OptionProgram : IProgram
{
    private const string StatusText = "option";
    private const string MenuPrompt = "고를 번호:";
    private const string VolumePrompt = "볼륨 (0~100):";
    private const string SavingText = "저장하는 중입니다...";

    // 항목 이름 뒤 값이 시작하는 칸과 구분선의 최대 길이
    private const int ValueColumn = 20;
    private const int MaxRuleColumns = 76;

    // 메뉴 번호
    private const string TypingSoundMenu = "1";
    private const string VolumeMenu = "2";
    private const string LogoutMenu = "3";
    private const string QuitMenu = "4";

    private readonly OptionSettings _settings;
    private readonly IOptionHost _host;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 메뉴 아래에 보일 안내(없으면 빈 문자열)
    private string _message = string.Empty;

    // 볼륨 값을 묻는 중인지, 로그아웃이나 종료를 기다리는 중인지 여부
    private bool _isAskingVolume;
    private bool _isLeaving;

    public OptionProgram(OptionSettings settings, IOptionHost host)
    {
        _settings = settings;
        _host = host;
    }

    public void Start(TerminalSession session)
    {
        // 다른 pane에서 바꾼 설정도 바로 보이게 구독
        _session = session;
        _session.SetStatus(StatusText);
        _settings.Changed += Render;
        ShowMenu();
    }

    public void HandleKey(Key key)
    {
        // 번호는 입력줄로 받음
    }

    public void HandleLine(string line)
    {
        // 저장을 기다리는 동안에는 더 받지 않음
        if (_isLeaving)
        {
            return;
        }

        if (_isAskingVolume)
        {
            ApplyVolume(line);
            return;
        }

        Choose(line.Trim());
    }

    public void Tick(float deltaTime)
    {
        // 설정이 바뀔 때만 다시 그림
    }

    public void Interrupt()
    {
        _settings.Changed -= Render;
    }

    // 고른 번호의 항목을 실행한다
    private void Choose(string number)
    {
        switch (number)
        {
            case "":
                _message = string.Empty;
                break;
            case TypingSoundMenu:
                _settings.ToggleTypingSound();
                _message = $"타건음: {GetSoundText()}";
                break;
            case VolumeMenu:
                // 이어서 볼륨 값을 물음
                _isAskingVolume = true;
                _message = string.Empty;
                Render();
                _session.EnableLineInput(VolumePrompt);
                return;
            case LogoutMenu:
                Leave(_host.Logout);
                return;
            case QuitMenu:
                Leave(_host.Quit);
                return;
            default:
                _message = "1부터 4 사이의 번호를 입력하세요.";
                break;
        }

        Render();
    }

    // 입력한 볼륨을 맞춰 넣고 메뉴로 돌아간다(빈 줄이면 그대로)
    private void ApplyVolume(string line)
    {
        _isAskingVolume = false;
        string text = line.Trim();
        if (text.Length == 0)
        {
            _message = string.Empty;
        }
        else if (int.TryParse(text, out int volume))
        {
            _settings.SetVolume(volume);
            _message = $"볼륨: {_settings.Volume}";
        }
        else
        {
            _message = "0부터 100 사이의 숫자를 입력하세요.";
        }

        ShowMenu();
    }

    // 저장 중임을 보이고 입력을 막은 뒤 로그아웃이나 종료를 맡긴다
    private void Leave(Action leave)
    {
        _isLeaving = true;
        _message = SavingText;
        Render();
        _session.DisableLineInput();
        leave();
    }

    // 메뉴 화면과 번호 입력줄을 보인다
    private void ShowMenu()
    {
        Render();
        _session.EnableLineInput(MenuPrompt);
    }

    // 현재 설정으로 화면을 그린다
    private void Render()
    {
        string rule = new('=', Math.Max(1, Math.Min(_session.Columns, MaxRuleColumns)));
        string logout = _host.IsLocal ? "시작 메뉴로" : "로그아웃";
        _lines.Clear();
        _lines.Add(" option");
        _lines.Add(rule);
        _lines.Add($"  [1] 타건음{TerminalColumns.At(ValueColumn)}{GetSoundText()}");
        _lines.Add($"  [2] 볼륨{TerminalColumns.At(ValueColumn)}{_settings.Volume}");
        _lines.Add($"  [3] {logout}");
        _lines.Add("  [4] 게임 종료");
        _lines.Add(rule);
        if (_message.Length > 0)
        {
            _lines.Add($" {_message}");
        }

        _session.SetScreen(_lines);
    }

    private string GetSoundText()
    {
        return _settings.IsTypingSoundOn ? "켜짐" : "꺼짐";
    }
}
