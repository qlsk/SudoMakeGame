using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// 프로그램 화면의 머리글과 상자가 pane 크기에 맞게 그려지는지 확인하는 테스트
public class ScreenFrameTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    // 아스키 아트를 이루는 줄 하나(줄마다 색이 붙으므로 한 줄로 확인)
    private const string CodeArt = @" / _/ _ \/ _` / -_)";
    private const string StatsArt = "(_-<  _/ _` |  _(_-<";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 지식을 모두 배우고 재화가 쌓여 항목이 가장 많이 보이는 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            _state.AddKnowledge(knowledge.Type);
        }

        // 중형 게임까지 빌드할 수 있게 코드 한계치를 올림
        for (int i = 0; i < 12; i++)
        {
            _state.AddUpgradeLevel(UpgradeType.Hdd);
        }

        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            _state.Add(resource.Type, 999999999d);
        }

        _state.MarkReadmeRead();
        _state.MarkStatsRun();
        _state.RecordBuild();
        VirtualFileSystem fileSystem = new();
        CommandShell shell = new(_state, null, () => new OptionProgram(new OptionSettings(), new FakeHost()));
        _session = new TerminalSession(shell, fileSystem);
        new ProgramInstaller(_state, fileSystem).Update();
    }

    [Test]
    public void EveryScreen_FitsInColumns(
        [Values("option", "stats", "build", "release", "debug", "ai", "format")] string program,
        [Values(145, 71, 34)] int columns)
    {
        _session.Columns = columns;
        _session.Submit($"./bin/{program}");
        Assert.That(_session.IsProgramRunning, Is.True);
        AssertScreenFits(columns);
    }

    [TestCase(145)]
    [TestCase(71)]
    [TestCase(34)]
    public void BuildAndRelease_FitWhileWorking(int columns)
    {
        // 재료를 묻는 화면과 가장 큰 규모의 진행 화면
        _session.Columns = columns;
        _session.Submit("./bin/build");
        _session.Submit("3");
        AssertScreenFits(columns);
        for (int i = 0; i < 3; i++)
        {
            _session.Submit("0");
        }

        Assert.That(_state.Builds.Count, Is.EqualTo(1));
        _state.Tick(100d);
        _session.Tick(0.1f);
        AssertScreenFits(columns);
        _session.InterruptProgram();

        _session.Submit("./bin/release");
        _session.HandleKey(Key.Enter);
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Contain("배포 완료"));
        AssertScreenFits(columns);
    }

    [Test]
    public void Art_ShowsOnlyWhenItFits()
    {
        _session.Columns = 71;
        _session.Rows = 60;
        _session.Submit("./bin/stats");
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Contain(StatsArt));

        // 낮은 pane에서는 내용이 밀려나지 않게 이름만 한 줄로 표시
        _session.Rows = 20;
        _session.Tick(0.2f);
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Not.Contain(StatsArt));
        Assert.That(_session.ScreenLines[0], Does.Contain("stats"));
    }

    [TestCase(145, 38)]
    [TestCase(71, 18)]
    [TestCase(34, 18)]
    public void Code_KeepsHeaderWhileSourceGrows(int columns, int rows)
    {
        // 소스가 화면보다 길어져도 이름과 제목이 위에 남고 화면을 넘지 않음
        CreateEmptyCode();
        _session.Columns = columns;
        _session.Rows = rows;
        _session.Submit("./bin/code");
        for (int i = 0; i < 450; i++)
        {
            _session.HandleKey(Key.A);
        }

        IReadOnlyList<string> lines = _session.ScreenLines;
        Assert.That(lines.Take(5).Any(line => line.Contains("소스 코드")), Is.True);
        Assert.That(lines.Any(line => line.Contains(CodeArt)), Is.EqualTo(rows >= 24));
        Assert.That(lines.Sum(line => CountRows(line, columns)), Is.LessThanOrEqualTo(rows));
        Assert.That(lines.Last(), Does.EndWith("_"));
    }

    [Test]
    public void Code_RedrawsWhenPaneIsResized()
    {
        CreateEmptyCode();
        _session.Columns = 145;
        _session.Submit("./bin/code");
        _session.Columns = 34;
        _session.Tick(0.1f);
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Not.Contain(CodeArt));
    }

    // 타이핑을 받을 수 있게 코드를 비운다
    private void CreateEmptyCode()
    {
        double code = _state.GetAmount(ResourceType.Code);
        Assert.That(_state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, code) }), Is.True);
    }

    private void AssertScreenFits(int columns)
    {
        foreach (string line in _session.ScreenLines)
        {
            AssertFits(Strip(line), columns);
        }
    }

    // 칸 태그로 나눈 조각이 다음 칸이나 화면 끝을 넘지 않는지 확인한다
    private static void AssertFits(string line, int columns)
    {
        // 칸 태그가 없는 안내 문장은 줄이 바뀌어도 됨
        if (!line.Contains("<pos="))
        {
            return;
        }

        int start = 0;
        string[] pieces = Regex.Split(line, @"<pos=([\d.]+)em>");
        for (int i = 0; i < pieces.Length; i += 2)
        {
            int end = columns;
            if (i + 1 < pieces.Length)
            {
                float em = float.Parse(pieces[i + 1], CultureInfo.InvariantCulture);
                end = (int)Math.Round(em / TerminalColumns.CharacterWidth);
            }

            Assert.That(start + TerminalColumns.Measure(pieces[i]), Is.LessThanOrEqualTo(end), line);
            start = end;
        }
    }

    // 폭을 넘어 바뀌는 줄까지 센다
    private static int CountRows(string line, int columns)
    {
        string plain = Regex.Replace(Strip(line), "<pos=[^>]*>", string.Empty);
        return Math.Max(1, (int)Math.Ceiling(TerminalColumns.Measure(plain) / (double)columns));
    }

    private static string Strip(string line)
    {
        return Regex.Replace(line, "</?(color|noparse)[^>]*>", string.Empty);
    }

    // 아무 일도 하지 않는 저장 담당
    private class FakeHost : IOptionHost
    {
        public bool IsLocal => true;

        public void Logout()
        {
        }

        public void Quit()
        {
        }

        public bool CanReset => true;

        public void ResetProgress()
        {
        }
    }
}
