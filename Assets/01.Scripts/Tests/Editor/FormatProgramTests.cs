using System;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// format의 명령어와 화면이 맞게 동작하는지 확인하는 테스트
public class FormatProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 누적 팬 400을 채워 format가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Add(ResourceType.Fans, 400d);
        VirtualFileSystem fileSystem = new();
        new ProgramInstaller(_state, fileSystem).Update();
        _session = new TerminalSession(new CommandShell(_state), fileSystem) { Columns = 145 };
        _session.Submit("./bin/format");
    }

    [Test]
    public void Format_AsksBeforeResetting()
    {
        Assert.That(GetScreen(), Does.Contain("400 / 400").And.Contain("포맷하면 +3"));
        _session.Submit("format");
        Assert.That(GetScreen(), Does.Contain("사라짐").And.Contain("권한 조각 +3"));
        Assert.That(_session.LineInputPrompt, Does.Contain("yes/no"));

        // yes가 아니면 취소
        _session.Submit(string.Empty);
        Assert.That(GetScreen(), Does.Contain("취소했습니다"));
        Assert.That(_state.FormatCount, Is.EqualTo(0));

        // 포맷하면 같은 화면에서 바로 업그레이드를 살 수 있음
        _session.Submit("format");
        _session.Submit("yes");
        Assert.That(_state.FormatCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("포맷 1회").And.Contain("0 / 50.0k").And.Contain("권한 조각 +3"));
        Assert.That(_session.OutputLines, Is.Empty);
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("구매 완료: ls -a").And.Contain("구매함"));
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("unzip: 포맷을 1번 더 해야 열립니다"));
    }

    [Test]
    public void Format_ShowsMissingFans()
    {
        // 포맷한 직후에는 두 번째 조건까지 남은 팬을 보임
        _state.Format();
        _state.Add(ResourceType.Fans, 0.5d);
        _session.Tick(1f);
        Assert.That(GetScreen(), Does.Contain("남은 팬").And.Contain("50.0k"));
        _session.Submit("format");
        Assert.That(GetScreen(), Does.Contain("누적 팬이 50.0k명 부족합니다"));
        _session.Submit("yes");
        Assert.That(GetScreen(), Does.Contain("알 수 없는 명령어입니다"));
        Assert.That(_state.FormatCount, Is.EqualTo(1));
    }

    [Test]
    public void Buy_ShowsWhyItFails()
    {
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("ls -a: 포맷을 1번 더 해야 열립니다"));
        _state.Format();
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("ls -a: 권한 조각이 부족합니다"));

        _state.Format();
        _state.Format();
        _state.Add(ResourceType.PermissionFragment, 7d);
        for (int i = 0; i < 4; i++)
        {
            _session.Submit("buy");
        }

        Assert.That(GetScreen(), Does.Contain("모두 구매했습니다"));
    }

    // 상태마다 달라지는 글자와 큰 팬 수가 칸을 넘지 않아야 함
    [TestCase(145)]
    [TestCase(71)]
    [TestCase(34)]
    public void Screen_FitsInColumns(int columns)
    {
        _session.Columns = columns;
        _session.Tick(1f);
        AssertScreenFits(columns);
        _session.Submit("format");
        AssertScreenFits(columns);

        _session.Submit("no");
        for (int i = 0; i < 3; i++)
        {
            _state.Format();
        }

        _state.Add(ResourceType.Fans, 999999999d);
        _session.Submit("buy");
        AssertScreenFits(columns);
    }

    private void AssertScreenFits(int columns)
    {
        foreach (string line in _session.ScreenLines)
        {
            AssertFits(Regex.Replace(line, "</?(color|noparse)[^>]*>", string.Empty), columns);
        }
    }

    private string GetScreen()
    {
        return string.Join("\n", _session.ScreenLines);
    }

    // 칸 태그로 나눈 조각이 다음 칸이나 화면 끝을 넘지 않는지 확인한다
    private static void AssertFits(string line, int columns)
    {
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
}
