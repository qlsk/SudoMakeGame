using NUnit.Framework;
using UnityEditor;

// 조건을 채울 때마다 프로그램이 루트에 하나씩 생기는지 확인하는 테스트
public class UnlockTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private ProgramInstaller _installer;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _fileSystem = new VirtualFileSystem();
        _installer = new ProgramInstaller(_state, _fileSystem);
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
    }

    [Test]
    public void Root_AtStart_HasOnlyReadme()
    {
        _installer.Update();
        Assert.That(_fileSystem.Root.Children.Count, Is.EqualTo(1));
        Assert.That(_fileSystem.Root.GetChild("README.txt"), Is.Not.Null);
    }

    [Test]
    public void Code_AppearsAfterReadingReadme()
    {
        // 없는 파일을 읽는 것으로는 열리지 않음
        _session.Submit("cat nothing.txt");
        AssertInstalled(ProgramNames.Code, false);

        _session.Submit("cat ./README.txt");
        AssertInstalled(ProgramNames.Code, true);
        AssertInstalled(ProgramNames.Stats, false);
    }

    [Test]
    public void StatsAndBuild_AppearWithTotalCode()
    {
        _state.WriteCode();
        AssertInstalled(ProgramNames.Stats, true);
        AssertInstalled(ProgramNames.Build, false);

        _state.Add(ResourceType.Code, 28d);
        AssertInstalled(ProgramNames.Build, false);
        _state.Add(ResourceType.Code, 1d);
        AssertInstalled(ProgramNames.Build, true);
    }

    [Test]
    public void Release_AppearsAfterBuild_ThenLearnAndUpgradeAfterRelease()
    {
        AssertInstalled(ProgramNames.Release, false);
        _state.RecordBuild();
        AssertInstalled(ProgramNames.Release, true);
        AssertInstalled(ProgramNames.Learn, false);

        _state.RecordRelease();
        AssertInstalled(ProgramNames.Learn, true);
        AssertInstalled(ProgramNames.Upgrade, true);
    }

    [Test]
    public void DebugAndAi_AppearWithKnowledge()
    {
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        AssertInstalled(ProgramNames.Debug, true);
        AssertInstalled(ProgramNames.Ai, false);

        _state.AddKnowledge(KnowledgeType.ArtificialIntelligence);
        AssertInstalled(ProgramNames.Ai, true);
    }

    [Test]
    public void Reboot_NeedsAllEarlyKnowledgeAndFans()
    {
        // 초반 지식을 모두 배워도 팬이 모자라면 열리지 않음
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (knowledge.Phase == GamePhase.Early && knowledge.Type != KnowledgeType.Git)
            {
                _state.AddKnowledge(knowledge.Type);
            }
        }

        _state.Add(ResourceType.Fans, 399d);
        AssertInstalled(ProgramNames.Reboot, false);

        // 팬을 채워도 지식이 하나 모자라면 열리지 않음
        _state.Add(ResourceType.Fans, 1d);
        AssertInstalled(ProgramNames.Reboot, false);
        _state.AddKnowledge(KnowledgeType.Git);
        AssertInstalled(ProgramNames.Reboot, true);
    }

    // 해금을 반영한 뒤 실행 파일이 루트에 있는지 확인한다
    private void AssertInstalled(string name, bool isInstalled)
    {
        _installer.Update();
        Assert.That(_fileSystem.Root.GetChild(name) != null, Is.EqualTo(isInstalled), name);
    }
}
