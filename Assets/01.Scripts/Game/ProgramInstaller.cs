using System;

// 해금 조건을 채운 프로그램의 실행 파일을 bin/에 만들고, 포맷하면 지우고, README.txt의 안내와 숨김 파일을 여는 클래스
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
        ProgramNames.Learn,
        ProgramNames.Upgrade,
        ProgramNames.Debug,
        ProgramNames.Ai,
        ProgramNames.Format,
    };

    // 실행 파일을 새로 만들었을 때 알림(프로그램 이름)
    public event Action<string> ProgramInstalled;

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly VirtualFileSystem _fileSystem;

    // README.txt에 화면 분할 안내를 넣었는지 여부
    private bool _hasPaneGuide;

    // 파일을 마지막으로 정리했을 때의 포맷 횟수
    private int _formatCount;

    public ProgramInstaller(GameState state, VirtualFileSystem fileSystem)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _fileSystem = fileSystem;
    }

    // 새로 해금된 프로그램과 안내가 있으면 파일 시스템에 반영한다
    public void Update()
    {
        // 포맷했으면 조건이 초기화된 프로그램부터 지움
        if (_formatCount != _state.FormatCount)
        {
            _formatCount = _state.FormatCount;
            RemoveLockedPrograms();
        }

        foreach (string name in Names)
        {
            // 이미 있는 파일은 조건을 다시 확인하지 않음
            if (_fileSystem.Bin.GetChild(name) == null && _rules.IsProgramUnlocked(name))
            {
                _fileSystem.Bin.Add(new VirtualFile(name, VirtualFileType.Executable));
                ProgramInstalled?.Invoke(name);
            }
        }

        // 포맷 업그레이드 ls -a를 사면 숨김 파일이 보임
        _fileSystem.CanSeeHidden = _state.HasFormatUpgrade(FormatUpgradeType.ListAll);

        // 터미널 지식을 배우면 화면 분할 단축키를 알려 줌
        if (!_hasPaneGuide && _state.HasKnowledge(KnowledgeType.Terminal))
        {
            _hasPaneGuide = true;
            _fileSystem.ShowPaneGuide();
        }
    }

    // 해금 조건을 더 이상 채우지 못하는 프로그램의 실행 파일을 지운다
    private void RemoveLockedPrograms()
    {
        foreach (string name in Names)
        {
            if (!_rules.IsProgramUnlocked(name))
            {
                _fileSystem.Bin.Remove(name);
            }
        }
    }
}
