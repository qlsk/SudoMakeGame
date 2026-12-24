using System;

// 해금 조건을 채운 프로그램의 실행 파일을 만들고, README.txt의 안내와 숨김 파일을 여는 클래스
public class ProgramInstaller
{
    // 해금을 확인할 프로그램(해금 순서)
    private static readonly string[] Names =
    {
        ProgramNames.Option,
        ProgramNames.Code,
        ProgramNames.Stats,
        ProgramNames.Build,
        ProgramNames.Release,
        ProgramNames.Upgrade,
        ProgramNames.Debug,
    };

    // 실행 파일을 새로 만들었을 때 알림(프로그램 이름)
    public event Action<string> ProgramInstalled;

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly VirtualFileSystem _fileSystem;

    // README.txt에 화면 분할 안내를 넣었는지 여부
    private bool _hasPaneGuide;

    public ProgramInstaller(GameState state, VirtualFileSystem fileSystem)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _fileSystem = fileSystem;
    }

    // 프로그램이 생겼다고 알리는 공지를 만든다(debug는 함께 늘어난 pane도 알려 줌)
    public static string GetNotice(string name)
    {
        string notice = $"{name} 프로그램이 생겼습니다.";
        return name == ProgramNames.Debug ? $"{notice} pane +1 (Ctrl + T)" : notice;
    }

    // 새로 해금된 프로그램과 안내가 있으면 파일 시스템에 반영한다
    public void Update()
    {
        foreach (string name in Names)
        {
            // 이미 있는 파일은 조건을 다시 확인하지 않음
            if (_fileSystem.FindProgram(name) == null && _rules.IsProgramUnlocked(name))
            {
                _fileSystem.AddProgram(name);
                ProgramInstalled?.Invoke(name);
            }
        }

        // 파일 시스템 스킬을 배우면 숨김 파일이 보임
        _fileSystem.CanSeeHidden = _state.HasSkill(SkillType.FileSystem);

        // 화면을 나눌 수 있게 되면 화면 분할 단축키를 알려 줌
        if (!_hasPaneGuide && _state.PaneCapacity > 1)
        {
            _hasPaneGuide = true;
            _fileSystem.ShowPaneGuide();
        }
    }
}
