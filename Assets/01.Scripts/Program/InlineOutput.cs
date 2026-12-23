using System.Collections.Generic;

// 셸 명령어처럼 보이는 프로그램(unzip, sudo)이 셸 출력 아래에 이어 쓰는 줄을 모았다가 끝날 때 셸에 남기는 클래스
public class InlineOutput
{
    private readonly TerminalSession _session;

    // 프로그램이 새로 쓴 줄(아직 셸 출력에 남기지 않음)
    private readonly List<string> _lines = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _screen = new();

    public InlineOutput(TerminalSession session)
    {
        _session = session;
    }

    // 줄 하나를 이어 쓰고 화면을 다시 그린다
    public void Add(string line)
    {
        _lines.Add(line);
        Show();
    }

    // 지금까지의 셸 출력 아래에 새 줄을 붙여 화면에 그린다
    public void Show()
    {
        _screen.Clear();
        _screen.AddRange(_session.OutputLines);
        _screen.AddRange(_lines);
        _session.SetScreen(_screen);
    }

    // 새 줄을 셸 출력에 남긴다(같은 줄을 두 번 남기지 않음)
    public void Flush()
    {
        _session.AppendOutputLines(_lines);
        _lines.Clear();
    }

    // 새 줄을 셸 출력에 남기고 셸로 돌아간다
    public void Finish()
    {
        Flush();
        _session.ExitProgram();
    }
}
