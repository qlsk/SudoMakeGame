using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// upgrade가 해금된 항목만 상점 표로 보이고 번호로 살 수 있는지 확인하는 테스트
public class UpgradeProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 첫 배포를 끝내 upgrade가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.RecordRelease();
        _fileSystem = new VirtualFileSystem();
        new ProgramInstaller(_state, _fileSystem).Update();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem) { Columns = 145 };
    }

    [Test]
    public void Start_ShowsOnlyUnlockedUpgrades()
    {
        string screen = OpenUpgrade();
        Assert.That(screen, Does.Contain("코딩 연습").And.Contain("외주").And.Contain("HDD"));
        Assert.That(screen, Does.Contain("+- 능력치").And.Contain("+- 한계치"));

        // 보일 항목이 없는 상자는 제목도 보이지 않음
        Assert.That(screen, Does.Not.Contain("기획"));
        Assert.That(screen, Does.Not.Contain("+- 연구"));
    }

    [Test]
    public void Buy_SpendsAndRedraws()
    {
        _state.Add(ResourceType.Code, 100d);
        OpenUpgrade();
        _session.Submit("1");

        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(40d));
        string screen = GetScreen();
        Assert.That(screen, Does.Contain("구매 완료: 코딩 연습 Lv.1"));
        Assert.That(screen, Does.Contain("코드 78"));
        Assert.That(_session.IsLineInputEnabled, Is.True);

        _session.Submit("1");
        Assert.That(GetScreen(), Does.Contain("재화가 부족합니다: 코드"));
        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
    }

    [TestCase("0")]
    [TestCase("7")]
    [TestCase("abc")]
    public void Buy_InvalidNumber_ShowsRange(string line)
    {
        OpenUpgrade();
        _session.Submit(line);
        Assert.That(GetScreen(), Does.Contain("1부터 6 사이의 번호"));
    }

    [Test]
    public void MaxLevel_HasNoNumber()
    {
        _state.AddKnowledge(KnowledgeType.Terminal);
        for (int i = 0; i < 4; i++)
        {
            _state.AddUpgradeLevel(UpgradeType.Ram);
        }

        string line = OpenUpgrade().Split('\n').First(text => text.Contains("RAM"));
        Assert.That(line, Does.Contain("MAX"));
        _session.Submit("7");
        Assert.That(GetScreen(), Does.Contain("1부터 6 사이의 번호"));
    }

    [Test]
    public void Tick_RefreshesAmounts()
    {
        OpenUpgrade();
        _state.Add(ResourceType.Code, 123d);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Contain("코드 123"));
    }

    // 모든 업그레이드를 해금하고 레벨을 올려도 칸이 겹치거나 폭을 넘지 않아야 함
    [TestCase(145, 0)]
    [TestCase(145, 12)]
    [TestCase(145, 20)]
    [TestCase(71, 12)]
    [TestCase(34, 12)]
    public void AllUpgrades_FitInColumns(int columns, int level)
    {
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            _state.AddKnowledge(knowledge.Type);
        }

        while (!_state.IsCaffeineUnlocked)
        {
            _state.Add(ResourceType.Code, 500d);
            _state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, 500d) });
        }

        _state.Add(ResourceType.Fans, 1000000d);
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            for (int i = 0; i < level && (upgrade.MaxLevel == 0 || i < upgrade.MaxLevel); i++)
            {
                _state.AddUpgradeLevel(upgrade.Type);
            }
        }

        _session.Columns = columns;
        string screen = OpenUpgrade();
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            Assert.That(screen, Does.Contain(UpgradeText.GetName(upgrade.Type)));
        }

        foreach (string line in screen.Split('\n'))
        {
            AssertFits(line, columns);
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

    private string OpenUpgrade()
    {
        _session.Submit("./upgrade");
        return GetScreen();
    }

    // 색 태그를 뺀 화면을 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?color[^>]*>", string.Empty);
    }
}
