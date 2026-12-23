using UnityEngine.InputSystem;

// 관리자 암호를 숨겨서 입력받고 맞으면 엔딩을 시작하는 프로그램(틀린 횟수 규칙은 GDD 6.1)
public class SudoProgram : IProgram
{
    private const string Status = "sudo";

    private const string PromptStart = "[sudo] password for ";
    private const string PromptEnd = ":";

    // 프롬프트 뒤에 캐럿을 보일 칸 수
    private const int CaretColumns = 2;

    // 이만큼 틀리면 잠깐 멈췄다가 끝남(실제 sudo와 같음)
    private const int MaxAttempts = 3;
    private const float LockSeconds = 3f;

    private readonly GameState _state;

    private TerminalSession _session;
    private InlineOutput _output;

    // 암호를 묻는 줄(로그인했으면 아이디, 로컬이면 user)
    private string _prompt;

    // 틀린 횟수와 다 틀린 뒤 기다린 시간
    private int _failures;
    private float _lockedSeconds;

    private bool IsLocked => _failures >= MaxAttempts;

    public SudoProgram(GameState state)
    {
        _state = state;
    }

    public void Start(TerminalSession session)
    {
        // 셸 출력 아래에서 길이 힌트 없이 암호를 숨겨서 입력받음
        _session = session;
        _output = new InlineOutput(session);

        // 긴 아이디는 좁은 pane에서 캐럿 자리까지 한 줄에 들어가게 줄임
        int maxLength = session.Columns - PromptStart.Length - PromptEnd.Length - CaretColumns;
        _prompt = PromptStart + TerminalFormat.ShortenName(session.UserName, maxLength) + PromptEnd;

        _session.SetStatus(Status);
        _output.Show();
        _session.EnableLineInput(_prompt, true);
    }

    public void HandleKey(Key key)
    {
        // 암호는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        // 입력한 암호는 남기지 않고 프롬프트만 남김
        _output.Add(_prompt);

        // 맞으면 지금까지의 줄을 셸에 남기고 엔딩으로 넘어감
        if (line == _state.Secret.Password)
        {
            _output.Flush();
            _session.StartProgram(new EndingProgram(_state));
            return;
        }

        // 틀려도 패널티는 없고, 마지막으로 틀리면 입력을 막고 잠깐 기다림
        _failures++;
        if (IsLocked)
        {
            _session.DisableLineInput();
            return;
        }

        _output.Add("Sorry, try again.");
    }

    public void Tick(float deltaTime)
    {
        // 다 틀린 뒤 기다리는 시간이 지나면 셸로 돌아감
        if (!IsLocked)
        {
            return;
        }

        _lockedSeconds += deltaTime;
        if (_lockedSeconds >= LockSeconds)
        {
            _output.Add($"sudo: {MaxAttempts} incorrect password attempts");
            _output.Finish();
        }
    }

    public void Interrupt()
    {
        // 지금까지 쓴 줄만 셸에 남김
        _output.Flush();
    }
}
