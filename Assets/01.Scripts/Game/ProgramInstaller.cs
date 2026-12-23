// 해금 조건을 채운 프로그램의 실행 파일을 루트에 만드는 클래스
public class ProgramInstaller
{
    // 해금을 확인할 프로그램(해금 순서)
    private static readonly string[] Names =
    {
        ProgramNames.Code,
        ProgramNames.Stats,
        ProgramNames.Build,
        ProgramNames.Release,
        ProgramNames.Learn,
        ProgramNames.Upgrade,
        ProgramNames.Debug,
        ProgramNames.Ai,
        ProgramNames.Reboot,
    };

    private readonly UnlockRules _rules;
    private readonly VirtualFileSystem _fileSystem;

    public ProgramInstaller(GameState state, VirtualFileSystem fileSystem)
    {
        _rules = new UnlockRules(state);
        _fileSystem = fileSystem;
    }

    // 새로 해금된 프로그램이 있으면 루트에 실행 파일을 넣는다
    // TODO: reboot를 만들면 초기화된 프로그램의 파일 제거
    public void Update()
    {
        foreach (string name in Names)
        {
            // 이미 있는 파일은 조건을 다시 확인하지 않음
            if (_fileSystem.Root.GetChild(name) == null && _rules.IsProgramUnlocked(name))
            {
                _fileSystem.Root.Add(new VirtualFile(name, VirtualFileType.Executable));
            }
        }
    }
}
