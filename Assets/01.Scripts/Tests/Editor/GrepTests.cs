using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// grep이 정규표현식 스킬로 열리고 긴 build.log에서 뒷 조각을 찾아 주는지 확인하는 테스트(GDD 6.2)
public class GrepTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 첫 빌드 뒤로 수천 줄이 쌓인 build.log
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Secret.Restore("k7xq2mf94b", "pixel42", false);
        _fileSystem = new VirtualFileSystem();
        _fileSystem.InstallSecrets(_state.Secret);
        List<string> lines = new();
        for (int i = 0; i < 3000; i++)
        {
            lines.Add(BuildLogText.GetLine(GameScale.TripleA, i % BuildLogText.GetLineCount(GameScale.TripleA)));
        }

        _fileSystem.AppendBuildLog(lines);
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
    }

    [Test]
    public void Grep_IsLockedBeforeMilestone()
    {
        // 앞 이정표까지 배워도 정규표현식을 배우기 전에는 없는 명령어
        _state.RaiseSkill(SkillType.Compression);
        _session.Submit("grep BUILD_ID logs/build.log");
        Assert.That(GetOutput(), Is.EqualTo("bash: grep: command not found"));
    }

    [TestCase("grep BUILD_ID logs/build.log")]
    [TestCase("grep \"BUILD_ID\" logs/build.log")]
    [TestCase("grep 'BUILD_ID' ~/logs/build.log")]
    public void Grep_FindsLastPieceInLongLog(string command)
    {
        // 수천 줄 속에서 BUILD_ID 줄 하나만 찾고 검색어를 색으로 표시
        _state.RaiseSkill(SkillType.RegularExpression);
        _session.Submit(command);
        Assert.That(GetOutput(), Is.EqualTo("BUILD_ID: PASS[6:10] = \"f94b\""));
        Assert.That(string.Join("\n", _session.OutputLines), Does.Contain("<color=#F85149><noparse>BUILD_ID</noparse></color>"));
    }

    [Test]
    public void Grep_PrefixesFileNamesWhenSearchingSeveralFiles()
    {
        _state.RaiseSkill(SkillType.RegularExpression);
        _session.Submit("grep SudoMakeGame docs/README.txt logs/build.log");
        Assert.That(GetOutput(), Does.StartWith("docs/README.txt:").And.Not.Contain("build.log:"));
    }

    [Test]
    public void Grep_KeepsTagLikeTextAsIs()
    {
        // 검색어와 줄 속의 < > 가 태그로 처리되지 않음
        _state.RaiseSkill(SkillType.RegularExpression);
        _fileSystem.AppendBuildLog(new[] { "cat <파일>" });
        _session.Submit("grep <파일> logs/build.log");
        Assert.That(string.Join("\n", _session.OutputLines), Does.Contain("<noparse><파일></noparse>"));
    }

    [TestCase("grep", "usage: grep <검색어> <파일>")]
    [TestCase("grep BUILD_ID", "usage: grep <검색어> <파일>")]
    [TestCase("grep BUILD_ID nothing.log", "grep: nothing.log: No such file or directory")]
    [TestCase("grep nothing-here logs/build.log", "")]
    public void Grep_ExplainsWrongInput(string command, string expected)
    {
        _state.RaiseSkill(SkillType.RegularExpression);
        _session.Submit(command);
        Assert.That(GetOutput(), Is.EqualTo(expected));
    }

    // 셸 출력을 태그 없이 한 덩어리로 돌려준다
    private string GetOutput()
    {
        return Regex.Replace(string.Join("\n", _session.OutputLines), "</?(noparse|color)[^>]*>", string.Empty);
    }
}
