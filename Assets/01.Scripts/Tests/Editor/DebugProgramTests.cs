using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// debug의 명령어와 타이핑 수정이 맞게 동작하는지 확인하는 테스트
public class DebugProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // QA를 배워 debug가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
        _state.RaiseSkill(SkillType.QualityAssurance);
        VirtualFileSystem fileSystem = new();
        new ProgramInstaller(_state, fileSystem).Update();
        _session = new TerminalSession(new CommandShell(_state), fileSystem) { Columns = 145 };
    }

    [Test]
    public void InfoBugs_ShowsEveryBug()
    {
        Open();
        _session.Submit("info bugs");
        Assert.That(GetScreen(), Does.Contain("남은 버그가 없습니다"));

        Bug bug = _state.Bugs.Create();
        _session.Submit("info bugs");
        string screen = GetScreen();
        Assert.That(screen, Does.Contain($"#{bug.Id}").And.Contain(bug.Location).And.Contain(bug.Description));
    }

    [Test]
    public void Fix_FillsProgressAndReturnsWithEnter()
    {
        Bug bug = CreateBug(BugSeverity.Normal);
        Open();
        _session.Submit($"fix {bug.Id}");
        Assert.That(_session.IsLineInputEnabled, Is.False);
        PressKeys(15);
        Assert.That(GetScreen(), Does.Contain("[##########----------] 15 / 30"));

        PressKeys(15);
        Assert.That(bug.State, Is.EqualTo(BugState.Fixed));
        Assert.That(GetScreen(), Does.Contain("수정 완료  코드 +103.5"));

        // 계속 누르던 글자 키로는 돌아가지 않음
        PressKeys(3);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(GetScreen(), Does.Contain($"(debug) fix {bug.Id}").And.Contain("수정 완료"));
    }

    [Test]
    public void Fix_KeepsProgressAfterInterrupt()
    {
        Bug bug = CreateBug(BugSeverity.Critical);
        Open();
        _session.Submit($"fix #{bug.Id}");
        PressKeys(20);
        _session.InterruptProgram();
        Assert.That(_session.IsProgramRunning, Is.False);

        Open();
        _session.Submit($"fix {bug.Id}");
        Assert.That(GetScreen(), Does.Contain("20 / 80"));
    }

    [Test]
    public void Fix_StopsWhenBugIsFixedElsewhere()
    {
        Bug bug = CreateBug(BugSeverity.Normal);
        Open();
        _session.Submit($"fix {bug.Id}");
        PressKeys(29);
        _state.Bugs.Remove(bug);

        // 알아채기 전에 눌러도 보상은 없음
        PressKeys(1);
        Assert.That(GetScreen(), Does.Contain("이미 고쳐짐"));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(0d));
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.True);
    }

    [TestCase("fix", "사용법: fix <id>")]
    [TestCase("fix abc", "사용법: fix <id>")]
    [TestCase("fix 99", "#99 버그가 없습니다")]
    [TestCase("wontfix 1", "알 수 없는 명령어입니다: wontfix 1")]
    [TestCase("run", "알 수 없는 명령어입니다: run")]
    public void InvalidCommand_ShowsGuide(string line, string expected)
    {
        Open();
        _session.Submit(line);
        Assert.That(GetScreen(), Does.Contain(expected));
        Assert.That(_session.IsLineInputEnabled, Is.True);
    }

    // 모든 설명과 긴 위치가 칸을 넘지 않아야 함
    [TestCase(145)]
    [TestCase(71)]
    [TestCase(34)]
    public void InfoBugs_FitsInColumns(int columns)
    {
        _session.Columns = columns;
        Open();
        BugListSaveData bugs = new();
        foreach (string description in BugCatalog.Descriptions)
        {
            bugs.Items.Add(new BugSaveData { Id = 9999, Location = "sudomakegame.c:999", Description = description });
        }

        _state.Bugs.Restore(bugs);

        _session.Submit("info bugs");
        foreach (string line in _session.ScreenLines)
        {
            AssertFits(Regex.Replace(line, "</?(color|noparse)[^>]*>", string.Empty), columns);
        }
    }

    // 칸 태그로 나눈 조각이 다음 칸이나 화면 끝을 넘지 않는지 확인한다
    private static void AssertFits(string line, int columns)
    {
        int start = 0;
        string[] pieces = Regex.Split(line, @"<pos=([\d.]+)em>");
        for (int i = 0; i < pieces.Length; i += 2)
        {
            int end = start + TerminalColumns.Measure(pieces[i]);
            int next = i + 1 < pieces.Length
                ? (int)Math.Round(
                    double.Parse(pieces[i + 1], CultureInfo.InvariantCulture) / TerminalColumns.CharacterWidth)
                : columns;
            Assert.That(end, Is.LessThanOrEqualTo(next), line);
            start = next;
        }
    }

    // 원하는 심각도가 나올 때까지 버그를 만든다
    private Bug CreateBug(BugSeverity severity)
    {
        while (true)
        {
            Bug bug = _state.Bugs.Create();
            if (bug.Severity == severity)
            {
                return bug;
            }

            _state.Bugs.Remove(bug);
        }
    }

    private void Open()
    {
        _session.Submit("./bin/debug");
    }

    private void PressKeys(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _session.HandleKey(Key.A);
        }
    }

    // 색 태그를 뺀 화면을 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?(color|noparse)[^>]*>", string.Empty);
    }
}
