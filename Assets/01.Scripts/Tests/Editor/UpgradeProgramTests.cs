using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// upgrade가 해금된 항목만 상점 표로 보이고 방향키와 Enter로 살 수 있는지 확인하는 테스트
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
        Assert.That(_session.StatusText, Is.EqualTo("upgrade  ↑ / ↓ 이동  Enter 구매"));
        _session.HandleKey(Key.Enter);

        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(40d));
        string screen = GetScreen();
        Assert.That(screen, Does.Contain("구매 완료: 코딩 연습 Lv.1"));
        Assert.That(screen, Does.Contain("코드 78"));
        Assert.That(_session.IsLineInputEnabled, Is.False);

        // 산 항목을 고른 채로 두어 이어서 살 수 있음
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("재화가 부족합니다: 코드"));
        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
    }

    [Test]
    public void Arrows_MoveSelectionAndClearMessage()
    {
        OpenUpgrade();
        Assert.That(GetSelectedLine(), Does.Contain("코딩 연습"));

        // Enter의 안내는 다른 항목으로 옮기면 사라짐
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("재화가 부족합니다"));
        _session.HandleKey(Key.UpArrow);
        Assert.That(GetSelectedLine(), Does.Contain("코딩 연습"));
        Assert.That(GetScreen(), Does.Not.Contain("재화가 부족합니다"));

        // 다음 상자의 항목으로 이어지고, 끝에서 멈춤
        _session.HandleKey(Key.DownArrow);
        Assert.That(GetSelectedLine(), Does.Contain("외주"));
        for (int i = 0; i < 10; i++)
        {
            _session.HandleKey(Key.DownArrow);
        }

        string last = GetSelectedLine();
        _session.HandleKey(Key.DownArrow);
        Assert.That(GetSelectedLine(), Is.EqualTo(last));
    }

    [Test]
    public void NoUpgrades_KeysDoNotFail()
    {
        // 배포 전이라 열린 업그레이드가 없어도 오류 없이 안내함
        _state = new GameState(_state.Balance);
        _session.StartProgram(new UpgradeProgram(_state));
        _session.HandleKey(Key.DownArrow);
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("살 수 있는 업그레이드가 없습니다"));
    }

    [Test]
    public void MaxLevel_CannotBuyMore()
    {
        _state.AddKnowledge(KnowledgeType.Terminal);
        for (int i = 0; i < 4; i++)
        {
            _state.AddUpgradeLevel(UpgradeType.Ram);
        }

        OpenUpgrade();
        for (int i = 0; i < 10 && !GetSelectedLine().Contains("RAM"); i++)
        {
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetSelectedLine(), Does.Contain("RAM").And.Contain("MAX"));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("이미 최대 레벨입니다: RAM"));
        Assert.That(_state.GetUpgradeLevel(UpgradeType.Ram), Is.EqualTo(4));
    }

    // 모든 업그레이드가 열려 표가 화면보다 길어도 고른 항목이 항상 보여야 함
    [TestCase(145, 36)]
    [TestCase(71, 16)]
    [TestCase(34, 16)]
    public void LongTable_KeepsSelectionVisible(int columns, int rows)
    {
        UnlockAll();
        _session.Columns = columns;
        _session.Rows = rows;
        OpenUpgrade();
        int count = _state.Balance.Upgrades.Count;
        string[] names = new string[count];
        for (int i = 0; i < count; i++)
        {
            names[i] = _state.Balance.Upgrades.Single(
                upgrade => Regex.IsMatch(GetSelectedLine(), $@"em>{Regex.Escape(upgrade.DisplayName)}<pos")).DisplayName;
            Assert.That(_session.ScreenLines.Count, Is.LessThanOrEqualTo(rows));

            // 이름만 한 줄로 보이는 낮은 pane에서는 둘째 줄이 상자 제목이나 항목의 첫 줄
            if (rows < 24)
            {
                Assert.That(GetScreen().Split('\n')[1], Does.StartWith("+-").Or.Contain("Lv."));
            }

            _session.HandleKey(Key.DownArrow);
        }

        // 내려가는 동안 모든 항목을 한 번씩 고름
        Assert.That(names, Is.Unique);
        for (int i = count - 2; i >= 0; i--)
        {
            _session.HandleKey(Key.UpArrow);
            Assert.That(GetSelectedLine(), Does.Contain(names[i]));
        }

        Assert.That(GetScreen(), Does.Contain("+- 능력치"));
    }

    [Test]
    public void Header_HasNoAmounts()
    {
        // 재화 값은 stats에서 보므로 위에 표시하지 않음
        _state.Add(ResourceType.Code, 123d);
        Assert.That(OpenUpgrade(), Does.Not.Contain("코드 123"));
    }

    // 모든 업그레이드를 해금하고 레벨을 올려도 칸이 겹치거나 폭을 넘지 않아야 함
    [TestCase(145, 0)]
    [TestCase(145, 12)]
    [TestCase(145, 20)]
    [TestCase(71, 12)]
    [TestCase(34, 12)]
    public void AllUpgrades_FitInColumns(int columns, int level)
    {
        UnlockAll();
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            for (int i = 0; i < level && (upgrade.MaxLevel == 0 || i < upgrade.MaxLevel); i++)
            {
                _state.AddUpgradeLevel(upgrade.Type);
            }
        }

        _session.Columns = columns;
        _session.Rows = 1000;
        string screen = OpenUpgrade();
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            Assert.That(screen, Does.Contain(upgrade.DisplayName));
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

    // 모든 업그레이드가 보이게 한다
    private void UnlockAll()
    {
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            _state.AddKnowledge(knowledge.Type);
        }

        _state.Add(ResourceType.Fans, 1000000d);
    }

    // 선택 표시가 있는 줄을 찾는다(표시는 한 줄에만 있어야 함)
    private string GetSelectedLine()
    {
        return GetScreen().Split('\n').Single(line => Regex.IsMatch(line, @"^(\|<pos=[^>]*>)?><pos="));
    }

    private string OpenUpgrade()
    {
        _session.Submit("./bin/upgrade");
        return GetScreen();
    }

    // 색 태그를 뺀 화면을 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?color[^>]*>", string.Empty);
    }
}
