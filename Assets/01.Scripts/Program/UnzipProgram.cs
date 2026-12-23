using UnityEngine.InputSystem;

// .secret.zip의 비밀번호를 숨겨서 입력받고 맞으면 design_note.txt를 꺼내는 프로그램
public class UnzipProgram : IProgram
{
    private const string Status = "unzip";
    private const string NoteFileName = "design_note.txt";

    private readonly GameState _state;

    // 사용자가 입력한 압축 파일 경로
    private readonly string _path;

    private TerminalSession _session;
    private InlineOutput _output;

    // 비밀번호를 묻는 프롬프트(실제 unzip과 같은 모양)
    private string Prompt => $"[{_path}] {NoteFileName} password:";

    public UnzipProgram(GameState state, string path)
    {
        _state = state;
        _path = path;
    }

    public void Start(TerminalSession session)
    {
        // 셸 출력 아래에 이어 쓰고 비밀번호를 숨겨서 입력받음
        _session = session;
        _output = new InlineOutput(session);
        _session.SetStatus(Status);
        _output.Add($"<noparse>Archive:  {_path}</noparse>");
        _session.EnableLineInput(Prompt, true);
    }

    public void HandleKey(Key key)
    {
        // 비밀번호는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        // 입력한 비밀번호는 남기지 않고 프롬프트만 남김
        _output.Add($"<noparse>{Prompt}</noparse>");

        // 맞으면 기획 메모를 꺼내고 바로 저장
        if (line == _state.Secret.ZipPassword)
        {
            _state.Secret.MarkNoteExtracted();
            _session.FileSystem.ExtractDesignNote(_state.Secret);
            _state.MarkCheckpoint();
            _output.Add($"  inflating: {NoteFileName}");
        }
        else
        {
            _output.Add($"   skipping: {NoteFileName}         incorrect password");
        }

        _output.Finish();
    }

    public void Tick(float deltaTime)
    {
        // 입력만 기다리므로 진행할 것이 없음
    }

    public void Interrupt()
    {
        // 아무것도 꺼내지 않고 지금까지 쓴 줄만 셸에 남김
        _output.Flush();
    }
}
