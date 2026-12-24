using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 조건을 채울 때마다 프로그램이 하나씩 생기는지 확인하는 테스트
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
    public void Root_AtStart_HasOnlyDocsAndOption()
    {
        // 루트에는 docs/와 option만 있고, docs 안에 조작법과 게임 설명이 있음
        _installer.Update();
        Assert.That(
            _fileSystem.Root.Children.Select(file => file.Name), Is.EquivalentTo(new[] { "docs", "option" }));
        VirtualFile docs = _fileSystem.Root.GetChild("docs");
        Assert.That(docs.Children.Select(file => file.Name), Is.EquivalentTo(new[] { "README.txt", "GUIDE.txt" }));
    }

    [TestCase("README.txt", "GUIDE.txt")]
    [TestCase("GUIDE.txt", "README.txt")]
    public void BinAndCode_AppearAfterReadingBothDocuments(string first, string second)
    {
        // 하나만 여러 번 읽는 것으로는 bin/도 생기지 않음
        _session.Submit("cat nothing.txt");
        _session.Submit("cd docs");
        _session.Submit($"cat {first}");
        _session.Submit($"cat {first}");
        AssertInstalled(ProgramNames.Code, false);
        Assert.That(_fileSystem.Root.GetChild("bin"), Is.Null);

        // 나머지까지 읽으면 순서와 상관없이 bin/과 code가 함께 생김
        _session.Submit($"cat {second}");
        AssertInstalled(ProgramNames.Code, true);
        AssertInstalled(ProgramNames.Stats, false);
        Assert.That(
            _fileSystem.Root.GetChild("bin").Children.Select(file => file.Name), Is.EqualTo(new[] { "code" }));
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
    public void Release_AppearsAfterBuild_ThenUpgradeAfterRelease()
    {
        AssertInstalled(ProgramNames.Release, false);
        _state.RecordBuild();
        AssertInstalled(ProgramNames.Release, true);
        AssertInstalled(ProgramNames.Upgrade, false);
        _state.RecordRelease();
        AssertInstalled(ProgramNames.Upgrade, true);
    }

    [Test]
    public void Debug_AppearsWithQualityAssurance()
    {
        AssertInstalled(ProgramNames.Debug, false);
        _state.RaiseSkill(SkillType.QualityAssurance);
        AssertInstalled(ProgramNames.Debug, true);
    }

    // 해금을 반영한 뒤 실행 파일이 bin/에 있는지 확인한다
    private void AssertInstalled(string name, bool isInstalled)
    {
        _installer.Update();
        Assert.That(_fileSystem.Bin.GetChild(name) != null, Is.EqualTo(isInstalled), name);
    }
}
