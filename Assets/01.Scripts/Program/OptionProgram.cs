using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.InputSystem;

// 타건음, 볼륨, 배경음악, 동기화, 로그아웃, 게임 종료, 진행도 초기화, 화면 흔들림을 방향키로 고르는 설정 프로그램(GDD 3.7)
public class OptionProgram : IProgram, ISelectionProgram
{
    // 프로그램 이름과 조작 안내를 상태 줄에 함께 넣을 수 있는 최소 폭
    private const int FullStatusColumns = 64;
    private const string FullStatus = "option  ↑ / ↓ 이동  ← / → 음량  Enter 선택";
    private const string CompactStatus = "Enter 선택";
    private const string CompactVolumeStatus = "← / → 음량";

    private const string ResetPrompt = "초기화할까요? (yes/no):";
    private const string ConfirmAnswer = "yes";
    private const string SyncPrompt = "동기화할까요? (yes/no):";
    private const string SavingText = "저장하는 중입니다...";
    private const string ResettingText = "초기화하는 중입니다...";
    private const string SyncCanceledText = "동기화를 취소했습니다.";

    private readonly OptionSettings _settings;
    private readonly IOptionHost _host;
    private readonly OptionScreen _screen = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 메뉴 아래에 보일 안내(없으면 빈 문자열)
    private string _message = string.Empty;

    // 지금 하고 있는 일
    private OptionStep _step;

    // 로컬 진행을 옮길 계정의 아이디와 그 계정에 이미 진행이 있는지 여부
    private string _syncId = string.Empty;
    private bool _hasSyncProgress;

    // 기다리는 요청과 끝나면 할 일
    private Task _task;
    private Action _onTaskCompleted;

    public OptionProgram(OptionSettings settings, IOptionHost host)
    {
        _settings = settings;
        _host = host;
    }

    public void Start(TerminalSession session)
    {
        // 다른 pane에서 바꾼 설정도 바로 보이게 구독(키를 하나씩 받으므로 입력줄은 켜지 않음)
        _session = session;
        _settings.Changed += Render;
        Render();
    }

    public void HandleKey(Key key)
    {
        // 기다리거나 입력줄로 묻는 동안에는 메뉴를 움직이지 않음
        if (_step != OptionStep.Menu)
        {
            return;
        }

        switch (key)
        {
            case Key.UpArrow:
                MoveSelection(-1);
                break;
            case Key.DownArrow:
                MoveSelection(1);
                break;
            case Key.LeftArrow:
                AdjustVolume(-OptionSettings.VolumeStep);
                break;
            case Key.RightArrow:
                AdjustVolume(OptionSettings.VolumeStep);
                break;
            case Key.Enter:
            case Key.NumpadEnter:
                Choose();
                break;
        }
    }

    public void HandleLine(string line)
    {
        switch (_step)
        {
            case OptionStep.ResetConfirm:
                AnswerReset(line.Trim());
                break;
            case OptionStep.SyncId:
                EnterSyncId(line.Trim());
                break;
            case OptionStep.SyncPassword:
                EnterSyncPassword(line);
                break;
            case OptionStep.SyncConfirm:
                AnswerSync(line.Trim());
                break;
        }
    }

    public void Tick(float deltaTime)
    {
        // 항목을 고른 Enter가 빈 답으로 들어가지 않게 다음 프레임에 입력줄을 켬
        if (!_session.IsLineInputEnabled)
        {
            EnableStepInput();
        }

        TickTask();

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

    // 고른 항목을 옮기고 지난 안내를 지운다
    public void MoveSelection(int direction)
    {
        // 방향키를 누르고 있을 때의 반복은 HandleKey를 거치지 않으므로 여기서도 막음
        if (_step != OptionStep.Menu)
        {
            return;
        }

        _message = string.Empty;
        _screen.MoveSelection(direction);
        Render();
    }

    // 고른 항목이 볼륨이면 조절한다(바뀐 설정은 Changed로 다시 그림)
    private void AdjustVolume(int amount)
    {
        _message = string.Empty;
        switch (_screen.Selected)
        {
            case OptionItem.Volume:
                _settings.SetVolume(_settings.Volume + amount);
                break;
            case OptionItem.MusicVolume:
                _settings.SetMusicVolume(_settings.MusicVolume + amount);
                break;
        }
    }

    // 고른 항목을 실행한다
    private void Choose()
    {
        _message = string.Empty;
        switch (_screen.Selected)
        {
            case OptionItem.TypingSound:
                _settings.ToggleTypingSound();
                break;
            case OptionItem.ScreenShake:
                _settings.ToggleScreenShake();
                break;
            case OptionItem.Volume:
            case OptionItem.MusicVolume:
                _message = "← / → 로 조절하세요.";
                Render();
                break;
            case OptionItem.Sync when _host.IsLocal:
                _message = "시작 메뉴에서 만든 계정으로 로그인하세요. (빈 줄: 취소)";
                _step = OptionStep.SyncId;
                Render();
                break;
            case OptionItem.Sync:
                _message = "로컬로 시작했을 때만 쓸 수 있습니다.";
                Render();
                break;
            case OptionItem.Logout:
                Leave(_host.Logout, SavingText);
                break;
            case OptionItem.Quit:
                Leave(_host.Quit, SavingText);
                break;
            case OptionItem.Reset when _host.CanReset:
                // 되돌릴 수 없으므로 잃는 것을 보이고 한 번 더 물음
                _step = OptionStep.ResetConfirm;
                Render();
                break;
            case OptionItem.Reset:
                _message = "다른 곳에서 로그인해 초기화할 수 없습니다.";
                Render();
                break;
        }
    }

    // yes면 초기화를 맡기고, 다른 답이면 메뉴로 돌아간다
    private void AnswerReset(string answer)
    {
        if (answer == ConfirmAnswer)
        {
            _session.DisableLineInput();
            Leave(_host.ResetProgress, ResettingText);
            return;
        }

        ReturnToMenu("초기화를 취소했습니다.");
    }

    // 옮길 계정의 아이디를 받고 비밀번호를 묻는다
    private void EnterSyncId(string id)
    {
        if (id.Length == 0)
        {
            ReturnToMenu(SyncCanceledText);
            return;
        }

        // 비밀번호까지 치기 전에 형식부터 알려 줌
        if (!Account.IsValidId(id))
        {
            ReturnToMenu(ServerErrorText.Get(ServerError.InvalidId));
            return;
        }

        _syncId = id;
        _message = "비밀번호는 입력해도 화면에 보이지 않습니다.";
        _step = OptionStep.SyncPassword;
        Render();
        EnableStepInput();
    }

    // 옮길 계정으로 로그인한 뒤, 사라지는 것과 남는 것을 보이고 옮길지 묻는다
    private void EnterSyncPassword(string password)
    {
        if (password.Length == 0)
        {
            ReturnToMenu(SyncCanceledText);
            return;
        }

        Task<bool> task = _host.SignInForSyncAsync(_syncId, password);
        Wait("로그인하는 중...", task, () =>
        {
            _hasSyncProgress = task.Result;
            _step = OptionStep.SyncConfirm;
            Render();
            EnableStepInput();
        });
    }

    // yes면 로컬 진행을 계정으로 옮기고, 다른 답이면 메뉴로 돌아간다
    private void AnswerSync(string answer)
    {
        // 묻는 동안 다른 pane의 option에서 이미 옮겼으면 다시 옮기지 않음
        if (answer != ConfirmAnswer || !_host.IsLocal)
        {
            ReturnToMenu(SyncCanceledText);
            return;
        }

        Wait("동기화하는 중...", _host.SyncAsync(), () => ReturnToMenu("동기화했습니다. 이제 계정에 저장합니다."));
    }

    // 입력을 막고 요청이 끝나기를 기다린다
    private void Wait(string message, Task task, Action onCompleted)
    {
        _message = message;
        _step = OptionStep.Waiting;
        _task = task;
        _onTaskCompleted = onCompleted;
        _session.DisableLineInput();
        Render();
    }

    // 기다리던 요청이 끝났으면 다음 일을 하고, 실패했으면 이유를 보인다
    private void TickTask()
    {
        if (_task == null || !_task.IsCompleted)
        {
            return;
        }

        // 다음 요청을 시작할 수 있도록 먼저 비움
        Task task = _task;
        _task = null;
        try
        {
            // 실패한 요청이면 여기서 오류가 남
            task.GetAwaiter().GetResult();
            _onTaskCompleted();
        }
        catch (Exception exception)
        {
            ReturnToMenu(ServerErrorText.Get(exception));
        }
    }

    // 입력줄을 끄고 안내와 함께 메뉴로 돌아간다
    private void ReturnToMenu(string message)
    {
        _message = message;
        _step = OptionStep.Menu;
        _session.DisableLineInput();
        Render();
    }

    // 지금 묻는 것에 맞는 입력줄을 켠다(묻는 것이 없으면 켜지 않음)
    private void EnableStepInput()
    {
        switch (_step)
        {
            case OptionStep.ResetConfirm:
                _session.EnableLineInput(ResetPrompt);
                break;
            case OptionStep.SyncId:
                _session.EnableLineInput("아이디:");
                break;
            case OptionStep.SyncPassword:
                _session.EnableLineInput("비밀번호:", true);
                break;
            case OptionStep.SyncConfirm:
                _session.EnableLineInput(SyncPrompt);
                break;
        }
    }

    // 기다리는 이유를 보이고 더 받지 않게 한 뒤 로그아웃, 종료, 초기화를 맡긴다
    private void Leave(Action leave, string message)
    {
        _step = OptionStep.Leaving;
        _message = message;
        Render();
        leave();
    }

    // 초기화하거나 옮길지 묻는 중이면 확인 화면, 아니면 현재 설정을 그린다
    private void Render()
    {
        if (_step == OptionStep.ResetConfirm)
        {
            _screen.BuildResetConfirm(_lines, _session.Columns, _session.Rows);
        }
        else if (_step == OptionStep.SyncConfirm)
        {
            _screen.BuildSyncConfirm(_lines, _session.Columns, _session.Rows, _syncId, _hasSyncProgress);
        }
        else
        {
            _screen.Build(_lines, _session.Columns, _session.Rows, _settings, _host.IsLocal, _message);
        }

        _session.SetScreen(_lines);
        ShowStatus();
    }

    // 조작 안내를 상태 줄에 표시한다(좁으면 고른 항목에 쓰는 키만, 방향키를 받지 않을 때는 이름만)
    private void ShowStatus()
    {
        string status = FullStatus;
        if (_step != OptionStep.Menu)
        {
            status = ProgramNames.Option;
        }
        else if (_session.Columns < FullStatusColumns)
        {
            bool isVolume = _screen.Selected is OptionItem.Volume or OptionItem.MusicVolume;
            status = isVolume ? CompactVolumeStatus : CompactStatus;
        }

        if (status != _session.StatusText)
        {
            _session.SetStatus(status);
        }
    }
}
