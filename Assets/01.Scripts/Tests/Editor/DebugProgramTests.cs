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

    [Test]
    public void Fix_DoesNotContinueWithoutIssueTracker()
    {
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Minor);
        Open();
        _session.Submit($"fix {first.Id}");
        PressKeys(15);
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        Assert.That(second.FixProgress, Is.EqualTo(0d));
        Assert.That(GetScreen(), Does.EndWith("Enter를 누르면 돌아갑니다.").And.Not.Contain("기다리는 중"));

        // 기다리는 동안 버그가 생겨도 시작하지 않음
        _state.Bugs.Create();
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain($"#{first.Id} 수정 완료").And.Contain("10 / 10"));
    }

    [Test]
    public void IssueTracker_ContinuesWithOldestBugUntilNoneLeft()
    {
        _state.RaiseSkill(SkillType.IssueTracker);
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Minor);
        Bug third = CreateBug(BugSeverity.Minor);
        Open();
        _session.Submit($"fix {second.Id}");
        PressKeys(10);

        // 고친 결과를 남긴 채 가장 오래된 버그가 바로 시작됨
        Assert.That(second.State, Is.EqualTo(BugState.Fixed));
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(GetScreen(), Does.Contain($"#{first.Id}<pos").And.Contain(" 0 / 10"));
        Assert.That(GetScreen(), Does.Match(
            $"#{second.Id} 수정 완료  코드 \\+[\\d.]+\n아무 키나 눌러 고치세요.\nEnter를 누르면 돌아갑니다.$"));

        // 치기 시작하면 앞 결과만 남고 Enter도 고치는 키가 됨
        PressKeys(1);
        _session.HandleKey(Key.Enter);
        Assert.That(first.FixProgress, Is.EqualTo(2d));
        Assert.That(GetScreen(), Does.Contain($"#{second.Id} 수정 완료").And.EndWith("아무 키나 눌러 고치세요."));

        // 남은 버그가 없으면 예전처럼 Enter를 기다림
        PressKeys(18);
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        Assert.That(third.State, Is.EqualTo(BugState.Fixed));
        Assert.That(GetScreen(), Does.Contain($"#{third.Id} 수정 완료").And.EndWith("Enter를 누르면 돌아갑니다."));
        PressKeys(3);
        Assert.That(_session.IsLineInputEnabled, Is.False);

        // 돌아가면 고친 결과가 순서대로 남아 있음
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(GetScreen(), Does.Match(
            $"fix {second.Id}\n#{second.Id} 수정 완료.*\n#{first.Id} 수정 완료.*\n#{third.Id} 수정 완료"));
    }

    [Test]
    public void IssueTracker_StartsNewBugWhileWaiting()
    {
        _state.RaiseSkill(SkillType.IssueTracker);
        Bug first = CreateBug(BugSeverity.Minor);
        Open();
        _session.Submit($"fix {first.Id}");
        PressKeys(10);
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Match(
            $"#{first.Id} 수정 완료.*\n새 버그를 기다리는 중입니다.\nEnter를 누르면 돌아갑니다.$"));

        // 새 버그가 생기면 앞 결과를 남긴 채 바로 시작됨
        Bug second = CreateBug(BugSeverity.Minor);
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain($"#{second.Id}<pos").And.Contain(" 0 / 10"));
        Assert.That(GetScreen(), Does.Match(
            $"#{first.Id} 수정 완료.*\n아무 키나 눌러 고치세요.\nEnter를 누르면 돌아갑니다.$"));
        PressKeys(10);
        Assert.That(second.State, Is.EqualTo(BugState.Fixed));

        // 명령어 입력으로 돌아간 뒤에 생긴 버그는 시작하지 않음
        _session.HandleKey(Key.Enter);
        Bug third = CreateBug(BugSeverity.Minor);
        _session.Tick(0.1f);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(third.FixProgress, Is.EqualTo(0d));
    }

    [Test]
    public void IssueTracker_ReturnsWithEnterBeforeTypingNextBug()
    {
        _state.RaiseSkill(SkillType.IssueTracker);
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Minor);
        Open();
        _session.Submit($"fix {first.Id}");
        PressKeys(10);
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(second.FixProgress, Is.EqualTo(0d));

        // 직접 fix를 실행하면 첫 키부터 Enter도 고치는 키
        _session.Submit($"fix {second.Id}");
        Assert.That(GetScreen(), Does.Not.Contain("수정 완료").And.Not.Contain("돌아갑니다"));
        _session.HandleKey(Key.Enter);
        Assert.That(second.FixProgress, Is.EqualTo(1d));
    }

    [Test]
    public void IssueTracker_ContinuesWhenBugIsFixedElsewhere()
    {
        _state.RaiseSkill(SkillType.IssueTracker);
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Minor);
        Open();
        _session.Submit($"fix {first.Id}");
        PressKeys(3);
        _state.Bugs.Remove(first);
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain($"#{first.Id} 이미 고쳐짐").And.Contain($"#{second.Id}<pos"));

        // 자동 디버깅이 다음 버그를 고쳐도 안내는 그대로이고 Enter로 돌아갈 수 있음
        second.FixProgress = 4d;
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain(" 4 / 10").And.EndWith("Enter를 누르면 돌아갑니다."));
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.True);
    }

    [Test]
    public void Multitasking_ShowsProgressFromCodeOnlyWhileFixing()
    {
        _state.RaiseSkill(SkillType.IssueTracker);
        _state.RaiseSkill(SkillType.Multitasking, 5);
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Critical);
        Open();
        WriteCode(10);
        Assert.That(first.FixProgress, Is.EqualTo(0d));

        // code에서 친 키의 절반이 진행 막대에 보임
        _session.Submit($"fix {first.Id}");
        WriteCode(10);
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain("[##########----------] 5 / 10"));

        // 다 고치면 받은 코드를 보이고 다음 버그로 넘어감
        WriteCode(10);
        _session.Tick(0.1f);
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        Assert.That(GetScreen(), Does.Match($"#{first.Id} 수정 완료  코드 \\+[\\d.]+\n"));
        WriteCode(10);
        Assert.That(second.FixProgress, Is.EqualTo(5d));

        // 명령어 입력으로 돌아가거나 debug를 끄면 더 고치지 않음
        _session.HandleKey(Key.Enter);
        WriteCode(10);
        Assert.That(second.FixProgress, Is.EqualTo(5d));
        _session.Submit($"fix {second.Id}");
        _session.InterruptProgram();
        WriteCode(10);
        Assert.That(second.FixProgress, Is.EqualTo(5d));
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

    // 이미 출력한 목록도 pane 크기가 달라지면 새 폭에 맞춰야 함
    [TestCase(145, 71)]
    [TestCase(145, 34)]
    [TestCase(34, 145)]
    public void InfoBugs_RedrawsWhenPaneIsResized(int before, int after)
    {
        _session.Columns = before;
        Open();
        Bug bug = _state.Bugs.Create();
        _state.Bugs.Create();
        _session.Submit("info bugs");
        string shown = GetScreen();
        _state.Bugs.Remove(bug);

        _session.Columns = after;
        _session.Tick(0.1f);
        foreach (string line in _session.ScreenLines)
        {
            AssertFits(Regex.Replace(line, "</?(color|noparse)[^>]*>", string.Empty), after);
        }

        // 고친 버그도 출력했을 때 그대로 남고, 원래 폭으로 돌리면 처음과 같음
        Assert.That(GetScreen(), Does.Contain("버그 2개").And.Contain(bug.Location));
        _session.Columns = before;
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Is.EqualTo(shown));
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

    // 다른 pane의 code에서 친 것처럼 코드를 쓴다
    private void WriteCode(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.WriteCode();
        }
    }

    // 색 태그를 뺀 화면을 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?(color|noparse)[^>]*>", string.Empty);
    }
}
