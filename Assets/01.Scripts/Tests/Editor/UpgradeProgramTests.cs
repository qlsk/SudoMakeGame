using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// upgrade가 스킬트리를 GDD 3.5대로 보이고 방향키와 Enter로 살 수 있는지 확인하는 테스트
public class UpgradeProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 첫 배포를 끝내 upgrade가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.RecordRelease();
        VirtualFileSystem fileSystem = new();
        new ProgramInstaller(_state, fileSystem).Update();
        _session = new TerminalSession(new CommandShell(_state), fileSystem) { Columns = 145, Rows = 60 };
    }

    [Test]
    public void Tree_MatchesGddSample()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 4);
        _state.RaiseSkill(SkillType.AdvancedProgramming, 1);
        _state.RaiseSkill(SkillType.DeepWork, 1);
        _state.RaiseSkill(SkillType.BuildScript, 3);
        _state.RaiseSkill(SkillType.Cpu, 1);
        _state.RaiseSkill(SkillType.StoreListing, 2);
        _state.RaiseSkill(SkillType.Tmux, 1);
        _state.Add(ResourceType.Package, 310d);
        OpenUpgrade();
        for (int i = 0; i < 4; i++)
        {
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetScreen(), Does.Contain(string.Join("\n",
            "  기초 프로그래밍 [4/10]",
            "  ├── 심화 프로그래밍 [1/5]",
            "  │   └── ???",
            "  ├── 딥 워크 [1/5]",
            "> ├── 빌드 스크립트 [3/10]",
            "  │   ├── 멀티 플랫폼 [0/5]",
            "  │   ├── CPU [1/5]",
            "  │   └── 스토어 입점 [2/10]",
            "  │       └── 마케팅 [0/10]",
            "  ├── tmux [1/3]",
            "  │   └── 마우스 [0/1]",
            "  └── ???",
            "====")));
        Assert.That(GetScreen(), Does.EndWith(string.Join("\n",
            "빌드 스크립트  Lv.3 / 10",
            "효과 빌드 획득량 ×2.20 > ×2.60",
            "비용 패키지 256 (보유 310)")));
    }

    [Test]
    public void Buy_SpendsAndRedraws()
    {
        _state.Add(ResourceType.Code, 150d);
        OpenUpgrade();
        Assert.That(_session.StatusText, Is.EqualTo("upgrade  ↑ / ↓ 이동  Enter 구매"));
        _session.HandleKey(Key.Enter);

        // 바로 다음 스킬이 나타나도 고른 스킬은 그대로
        Assert.That(_state.GetSkillLevel(SkillType.BasicProgramming), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(50d));
        Assert.That(GetSelectedLine(), Is.EqualTo("> 기초 프로그래밍 [1/10]"));
        Assert.That(GetScreen(), Does.Contain("├── 빌드 스크립트 [0/10]"));
        Assert.That(GetScreen(), Does.Contain("비용 코드 240 (보유 50)").And.EndWith("구매 완료: 기초 프로그래밍 Lv.1"));

        // 이어서 살 코드가 모자라면 이유를 알려 줌
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.EndWith("재화가 부족합니다: 코드"));
        Assert.That(_state.GetSkillLevel(SkillType.BasicProgramming), Is.EqualTo(1));

        // 다른 스킬로 옮기면 안내가 사라짐
        _session.HandleKey(Key.DownArrow);
        Assert.That(GetScreen(), Does.Not.Contain("부족합니다"));
    }

    [Test]
    public void LockedSkill_ShowsOnlyCondition()
    {
        _state.RaiseSkill(SkillType.BasicProgramming);
        OpenUpgrade();
        SelectLast();
        Assert.That(GetSelectedLine(), Is.EqualTo("> └── ???"));
        Assert.That(GetScreen(), Does.EndWith("====\n기초 프로그래밍 Lv.5에 열림"));
        Assert.That(GetScreen(), Does.Not.Contain("파일 시스템"));

        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.EndWith("아직 열리지 않은 스킬입니다."));
    }

    [Test]
    public void Milestone_ShowsMissingFansInRed()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 5);
        _state.Add(ResourceType.Code, 30000d);
        _state.Add(ResourceType.Fans, 3210d);
        OpenUpgrade();
        SelectLast();
        Assert.That(GetScreen(), Does.Contain("조건 누적 팬 5.00k (보유 3.21k)\n비용 코드 30.0k (보유 30.0k)"));
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Contain("<color=#F85149>5.00k"));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.EndWith("누적 팬이 부족합니다."));

        _state.Add(ResourceType.Fans, 1790d);
        _session.HandleKey(Key.Enter);
        Assert.That(_state.HasSkill(SkillType.FileSystem), Is.True);
        Assert.That(GetScreen(), Does.Contain("자동 완성 [0/5]").And.Contain("압축 [0/1]"));
    }

    [Test]
    public void MultipleCosts_ShowEachResourceAndEveryShortage()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 5);
        _state.RaiseSkill(SkillType.FileSystem);
        _state.RaiseSkill(SkillType.QualityAssurance);
        _state.Add(ResourceType.Code, 150000d);
        OpenUpgrade();
        while (!GetSelectedLine().Contains("이슈 트래커"))
        {
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetScreen(), Does.Contain("비용 코드 150k (보유 150k)\n 패키지 1.00k (보유 0)\n 돈 100k (보유 0)"));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.EndWith("재화가 부족합니다: 패키지, 돈"));
    }

    [Test]
    public void MaxLevel_ShowsMaxInsteadOfCost()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        OpenUpgrade();
        Assert.That(GetScreen(), Does.EndWith("효과 코드 획득량 21\nMAX"));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.EndWith("이미 최대 레벨입니다: 기초 프로그래밍"));
    }

    [Test]
    public void Tmux_ShowsPaneControls()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 2);
        OpenUpgrade();
        Assert.That(GetScreen(), Does.Not.Contain("조작"));
        while (!GetSelectedLine().Contains("tmux"))
        {
            _session.HandleKey(Key.DownArrow);
        }

        // 사기 전에도, 최대 레벨이 된 뒤에도 보임
        const string controls = "\n조작 Ctrl + Q 추가, Ctrl + D 닫기, Ctrl + ← → 이동\n";
        Assert.That(GetScreen(), Does.Contain($"pane 1개 > 2개{controls}비용"));
        _state.Add(ResourceType.Code, 126300d);
        for (int i = 0; i < 3; i++)
        {
            _session.HandleKey(Key.Enter);
        }

        Assert.That(GetScreen(), Does.Contain($"pane 4개{controls}MAX"));
    }

    [Test]
    public void Colors_ShowSkillState()
    {
        // 기초 10레벨(완료), 빌드 스크립트(구매 가능), 딥 워크(코드 부족), 직감(잠김)
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        _state.RaiseSkill(SkillType.AdvancedProgramming);
        _state.Add(ResourceType.Package, 13d);
        _session.Submit("./bin/upgrade");
        string screen = string.Join("\n", _session.ScreenLines);
        Assert.That(screen, Does.Contain("<color=#3FB950>기초 프로그래밍 [10/10]"));
        Assert.That(screen, Does.Contain("</color>빌드 스크립트 [0/10]"));
        Assert.That(screen, Does.Contain("<color=#8B949E>딥 워크 [0/5]"));
        Assert.That(screen, Does.Contain("<color=#484F58>???"));
    }

    // 모든 스킬이 열려 트리가 화면보다 길어도 고른 스킬이 항상 보여야 함
    [TestCase(145, 36)]
    [TestCase(71, 16)]
    [TestCase(34, 16)]
    public void LongTree_KeepsSelectionVisible(int columns, int rows)
    {
        MaxAll();
        _session.Columns = columns;
        _session.Rows = rows;
        OpenUpgrade();
        foreach (SkillBalance skill in _state.Balance.Skills)
        {
            Assert.That(GetSelectedLine(), Does.Contain($"{skill.DisplayName} ["));
            Assert.That(_session.ScreenLines.Count, Is.LessThanOrEqualTo(rows));
            _session.HandleKey(Key.DownArrow);
        }

        // 끝에서 멈추고, 다시 올라가면 맨 위까지 보임
        Assert.That(GetSelectedLine(), Does.Contain("정규표현식"));
        for (int i = 0; i < _state.Balance.Skills.Count + 5; i++)
        {
            _session.HandleKey(Key.UpArrow);
        }

        Assert.That(GetSelectedLine(), Does.Contain("기초 프로그래밍"));
    }

    // 스킬을 하나씩 골라도 트리와 상세 내용이 폭을 넘지 않아야 함
    [TestCase(145, true)]
    [TestCase(71, true)]
    [TestCase(34, true)]
    [TestCase(34, false)]
    public void EverySkill_FitsInColumns(int columns, bool isMaxLevel)
    {
        if (isMaxLevel)
        {
            MaxAll();
        }
        else
        {
            // 앞 스킬만 1레벨씩 올려 지금 값과 다음 값, 비용이 모두 보이게 함
            foreach (SkillBalance skill in _state.Balance.Skills.Where(item => item.MaxLevel > 1))
            {
                _state.RaiseSkill(skill.Type);
            }

            _state.RaiseSkill(SkillType.BasicProgramming, 5);
            _state.RaiseSkill(SkillType.FileSystem);
            _state.RaiseSkill(SkillType.Compression);
        }

        _session.Columns = columns;
        OpenUpgrade();
        for (int i = 0; i < _state.Balance.Skills.Count; i++)
        {
            foreach (string line in _session.ScreenLines)
            {
                AssertFits(Regex.Replace(line, "</?color[^>]*>", string.Empty), columns);
            }

            _session.HandleKey(Key.DownArrow);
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

    private void MaxAll()
    {
        foreach (SkillBalance skill in _state.Balance.Skills)
        {
            _state.RaiseSkill(skill.Type, skill.MaxLevel);
        }
    }

    private void SelectLast()
    {
        for (int i = 0; i < _state.Balance.Skills.Count; i++)
        {
            _session.HandleKey(Key.DownArrow);
        }
    }

    // 선택 표시가 있는 줄을 찾는다(표시는 한 줄에만 있어야 함)
    private string GetSelectedLine()
    {
        return GetScreen().Split('\n').Single(line => line.StartsWith("> "));
    }

    private void OpenUpgrade()
    {
        _session.Submit("./bin/upgrade");
    }

    // 색 태그를 빼고 칸 태그는 빈칸으로 바꾼 화면을 돌려준다
    private string GetScreen()
    {
        string screen = Regex.Replace(string.Join("\n", _session.ScreenLines), "</?color[^>]*>", string.Empty);
        return Regex.Replace(screen, "<pos=[^>]*>", " ");
    }
}
