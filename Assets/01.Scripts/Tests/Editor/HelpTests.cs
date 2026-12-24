using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// help가 명령어와 단축키, 파일 색을 GDD 9장대로 알려 주는지 확인하는 테스트
public class HelpTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
    }

    [Test]
    public void Help_ListsCommandsThenKeysThenFileColors()
    {
        string help = GetHelp();
        Assert.That(help, Does.StartWith(
            "[기본 명령어]\n"
            + "help              사용 가능한 명령어와 단축키 보기\n"
            + "ls                현재 폴더의 파일 목록\n"
            + "cd <폴더>         폴더 이동 (.. 는 상위 폴더)\n"
            + "cat <파일>        파일 내용 읽기\n"
            + "clear             화면 지우기\n"
            + "\n"
            + "[입력]\n"
            + "Tab               명령어, 파일 이름 자동 완성\n"));
        Assert.That(help, Does.Contain(
            "\n[실행 제어]\n"
            + "Ctrl + X          실행 중인 프로그램 중단\n"
            + "\n"
            + "[파일 색]\n"));
        Assert.That(help, Does.EndWith("\n※ 모든 파일이 눈에 보이는 것은 아닙니다."));
    }

    [TestCase("흰색      일반 파일 (README.txt)", "#E6EDF3")]
    [TestCase("파란색    폴더 (docs/)", "#58A6FF")]
    [TestCase("초록색    실행 파일 (bin/code)", "#3FB950")]
    [TestCase("빨간색    압축파일", "#F85149")]
    public void Help_PaintsFileTypesInTheirColors(string text, string color)
    {
        Assert.That(GetRawHelp(), Does.Contain($"\n<color={color}>{text}</color>"));
    }

    [Test]
    public void Help_HidesLockedCommands()
    {
        // 배우기 전에는 파일 색 안내에서도 암호 탐색 명령어를 알려 주지 않음
        Assert.That(GetHelp(), Does.Not.Contain("unzip").And.Not.Contain("grep"));

        _state.RaiseSkill(SkillType.Compression);
        Assert.That(GetHelp(), Does.Contain("unzip <파일>").And.Not.Contain("grep"));
    }

    [Test]
    public void Help_AddsEachCommandWhenItsSkillIsLearned()
    {
        Assert.That(GetHelp(), Does.Not.Contain("ls -a"));

        // ls -a는 ls 바로 아래, 나머지는 기본 명령어 맨 뒤에 나옴
        _state.RaiseSkill(SkillType.FileSystem);
        Assert.That(GetHelp(), Does.Contain(
            "\nls                현재 폴더의 파일 목록\nls -a             숨김 파일까지 보기\ncd <폴더>"));
        _state.RaiseSkill(SkillType.Compression);
        _state.RaiseSkill(SkillType.RegularExpression);
        Assert.That(GetHelp(), Does.Match("clear .*\nunzip <파일> .*\ngrep <검색어> .*\n\n\\[입력\\]"));
    }

    [Test]
    public void Help_LeavesFinalCommandToDesignNote()
    {
        // 최종 명령어는 압축을 풀어야 읽을 수 있는 메모에서만 알려 줌
        Assert.That(GetHelp(), Does.Not.Contain("sudo"));
        Assert.That(SecretText.BuildDesignNote(_state.Secret), Does.Contain("sudo make game"));
    }

    [TestCase(SkillType.Tmux)]
    [TestCase(SkillType.QualityAssurance)]
    public void Help_ShowsPaneKeysWhenPaneIsAdded(SkillType skill)
    {
        Assert.That(GetHelp(), Does.Not.Contain("[화면 분할]"));

        _state.RaiseSkill(skill);
        Assert.That(GetHelp(), Does.Contain("[화면 분할]\nCtrl + T          화면 추가\n"));
    }

    // 새 셸에서 help를 실행한 출력을 태그 없이 돌려준다
    private string GetHelp()
    {
        return Regex.Replace(GetRawHelp(), "</?(noparse|color)[^>]*>", string.Empty);
    }

    // 새 셸에서 help를 실행한 출력을 태그까지 그대로 돌려준다
    private string GetRawHelp()
    {
        TerminalSession session = new(new CommandShell(_state), new VirtualFileSystem());
        session.Submit("help");
        return string.Join("\n", session.OutputLines);
    }
}
