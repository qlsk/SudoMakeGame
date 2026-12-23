using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 조건을 채울 때마다 프로그램이 bin/에 하나씩 생기는지 확인하는 테스트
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
    public void Root_AtStart_HasOnlyBinAndDocs()
    {
        // 루트에는 bin/과 docs/만, bin 안에는 option만 있고, docs 안에 조작법과 게임 설명이 있음
        _installer.Update();
        Assert.That(_fileSystem.Root.Children.Select(file => file.Name), Is.EquivalentTo(new[] { "bin", "docs" }));
        Assert.That(_fileSystem.Bin.Children.Select(file => file.Name), Is.EquivalentTo(new[] { "option" }));
        VirtualFile docs = _fileSystem.Root.GetChild("docs");
        Assert.That(docs.Children.Select(file => file.Name), Is.EquivalentTo(new[] { "README.txt", "GUIDE.txt" }));
    }

    [Test]
    public void Code_AppearsAfterReadingReadme()
    {
        // 없는 파일이나 GUIDE.txt를 읽는 것으로는 열리지 않음
        _session.Submit("cat nothing.txt");
        _session.Submit("cat docs/GUIDE.txt");
        AssertInstalled(ProgramNames.Code, false);

        // docs/로 들어가 README.txt를 읽으면 열림
        _session.Submit("cd docs");
        _session.Submit("cat README.txt");
        AssertInstalled(ProgramNames.Code, true);
        AssertInstalled(ProgramNames.Stats, false);
    }

    [Test]
    public void Build_AppearsAfterRunningStats()
    {
        // 코드를 얻으면 stats만 생기고, 코드가 많아도 build는 생기지 않음
        _state.WriteCode();
        AssertInstalled(ProgramNames.Stats, true);
        _state.Add(ResourceType.Code, 100d);
        AssertInstalled(ProgramNames.Build, false);

        // stats를 한 번 실행하면 생김
        _session.Submit("./bin/stats");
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
    public void Format_NeedsOnlyFans()
    {
        // 지식과 상관없이 누적 팬 400이면 열림
        _state.Add(ResourceType.Fans, 399d);
        AssertInstalled(ProgramNames.Format, false);
        _state.Add(ResourceType.Fans, 1d);
        AssertInstalled(ProgramNames.Format, true);
    }

    [Test]
    public void Format_KeepsOnlyUnlockedPrograms()
    {
        // 모든 프로그램과 build.log가 있는 상태에서 포맷
        _state.MarkReadmeRead();
        _state.Add(ResourceType.Code, 30d);
        _state.MarkStatsRun();
        _state.RecordBuild();
        _state.RecordRelease();
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        _state.Add(ResourceType.Fans, 400d);
        _fileSystem.AppendBuildLog(new[] { "make minigame" });
        AssertInstalled(ProgramNames.Upgrade, true);
        _state.Format();

        // debug는 지식이 조건이라 남음
        foreach (string name in new[] { "option", "code", "stats", "format", "debug" })
        {
            AssertInstalled(name, true);
        }

        Assert.That(_fileSystem.GetBuildLog(), Is.EqualTo("make minigame"));

        foreach (string name in new[] { "build", "release", "learn", "upgrade" })
        {
            AssertInstalled(name, false);
        }

        // 코드만으로는 돌아오지 않고, stats를 다시 실행하면 돌아옴
        _state.Add(ResourceType.Code, 30d);
        AssertInstalled(ProgramNames.Build, false);
        _session.Submit("./bin/stats");
        AssertInstalled(ProgramNames.Build, true);
    }

    // 해금을 반영한 뒤 실행 파일이 bin/에 있는지 확인한다
    private void AssertInstalled(string name, bool isInstalled)
    {
        _installer.Update();
        Assert.That(_fileSystem.Bin.GetChild(name) != null, Is.EqualTo(isInstalled), name);
    }
}
