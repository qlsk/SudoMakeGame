using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 타건음, 볼륨, 배경음악, 로그아웃, 게임 종료, 진행도 초기화, 화면 흔들림을 번호로 고르는 설정 프로그램(GDD 3.7)
public class OptionProgram : IProgram
{
    private const string StatusText = "option";
    private const string MenuPrompt = "고를 번호:";
    private const string VolumePrompt = "볼륨 (0~100):";
    private const string MusicVolumePrompt = "배경음악 (0~100):";
    private const string ResetPrompt = "초기화할까요? (yes/no):";
    private const string ConfirmAnswer = "yes";
    private const string SavingText = "저장하는 중입니다...";
    private const string ResettingText = "초기화하는 중입니다...";

    // 메뉴 번호
    private const string TypingSoundMenu = "1";
    private const string VolumeMenu = "2";
    private const string MusicVolumeMenu = "3";
    private const string LogoutMenu = "4";
    private const string QuitMenu = "5";
    private const string ResetMenu = "6";
    private const string ScreenShakeMenu = "7";

    private readonly OptionSettings _settings;
    private readonly IOptionHost _host;
    private readonly OptionScreen _screen = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 메뉴 아래에 보일 안내(없으면 빈 문자열)
    private string _message = string.Empty;

    // 볼륨이나 배경음악 볼륨 값을 묻는 중인지, 초기화할지 묻는 중인지, 로그아웃이나 종료를 기다리는 중인지 여부
    private bool _isAskingVolume;
    private bool _isAskingMusicVolume;
    private bool _isConfirmingReset;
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

        if (_isAskingVolume || _isAskingMusicVolume)
        {
            ApplyVolume(line);
            return;
        }

        if (_isConfirmingReset)
        {
            AnswerReset(line.Trim());
            return;
        }

        Choose(line.Trim());
    }

    public void Tick(float deltaTime)
    {
        // 설정이 바뀔 때 말고는 pane 크기가 달라졌을 때만 다시 그림
        if (!_screen.HasSameSize(_session.Columns, _session.Rows))
        {
            Render();
        }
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
                _message = $"타건음: {OptionScreen.GetSwitchText(_settings.IsTypingSoundOn)}";
                break;
            case ScreenShakeMenu:
                _settings.ToggleScreenShake();
                _message = $"화면 흔들림: {OptionScreen.GetSwitchText(_settings.IsScreenShakeOn)}";
                break;
            case VolumeMenu:
                // 이어서 볼륨 값을 물음
                _isAskingVolume = true;
                _message = string.Empty;
                _session.EnableLineInput(VolumePrompt);
                Render();
                return;
            case MusicVolumeMenu:
                _isAskingMusicVolume = true;
                _message = string.Empty;
                _session.EnableLineInput(MusicVolumePrompt);
                Render();
                return;
            case LogoutMenu:
                Leave(_host.Logout, SavingText);
                return;
            case QuitMenu:
                Leave(_host.Quit, SavingText);
                return;
            case ResetMenu when _host.CanReset:
                // 되돌릴 수 없으므로 잃는 것을 보이고 한 번 더 물음
                _isConfirmingReset = true;
                _message = string.Empty;
                _session.EnableLineInput(ResetPrompt);
                Render();
                return;
            case ResetMenu:
                _message = "다른 곳에서 로그인해 초기화할 수 없습니다.";
                break;
            default:
                _message = "1부터 7 사이의 번호를 입력하세요.";
                break;
        }

        Render();
    }

    // 입력한 볼륨을 물어본 항목에 맞춰 넣고 메뉴로 돌아간다(빈 줄이면 그대로)
    private void ApplyVolume(string line)
    {
        bool isMusic = _isAskingMusicVolume;
        _isAskingVolume = false;
        _isAskingMusicVolume = false;
        string text = line.Trim();
        if (text.Length == 0)
        {
            _message = string.Empty;
        }
        else if (!int.TryParse(text, out int volume))
        {
            _message = "0부터 100 사이의 숫자를 입력하세요.";
        }
        else if (isMusic)
        {
            _settings.SetMusicVolume(volume);
            _message = $"배경음악: {_settings.MusicVolume}";
        }
        else
        {
            _settings.SetVolume(volume);
            _message = $"볼륨: {_settings.Volume}";
        }

        ShowMenu();
    }

    // yes면 초기화를 맡기고, 다른 답이면 메뉴로 돌아간다
    private void AnswerReset(string answer)
    {
        _isConfirmingReset = false;
        if (answer == ConfirmAnswer)
        {
            Leave(_host.ResetProgress, ResettingText);
            return;
        }

        _message = "초기화를 취소했습니다.";
        ShowMenu();
    }

    // 기다리는 이유를 보이고 입력을 막은 뒤 로그아웃, 종료, 초기화를 맡긴다
    private void Leave(Action leave, string message)
    {
        _isLeaving = true;
        _message = message;
        _session.DisableLineInput();
        Render();
        leave();
    }

    // 메뉴 화면과 번호 입력줄을 보인다
    private void ShowMenu()
    {
        _session.EnableLineInput(MenuPrompt);
        Render();
    }

    // 초기화할지 묻는 중이면 확인 화면, 아니면 현재 설정을 그린다
    private void Render()
    {
        if (_isConfirmingReset)
        {
            _screen.BuildResetConfirm(_lines, _session.Columns, _session.Rows);
        }
        else
        {
            _screen.Build(_lines, _session.Columns, _session.Rows, _settings, _host.IsLocal, _message);
        }

        _session.SetScreen(_lines);
    }
}
