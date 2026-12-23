using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// learn이 배울 수 있는 지식만 보이고, 비용을 내고 배우면 효과가 붙는지 확인하는 테스트
public class LearnTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private ProgramInstaller _installer;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 첫 배포를 끝내 learn이 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.RecordRelease();
        _fileSystem = new VirtualFileSystem();
        _installer = new ProgramInstaller(_state, _fileSystem);
        _installer.Update();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem) { Columns = 145 };
    }

    [Test]
    public void Start_ShowsOnlyKnowledgeWithoutPrerequisites()
    {
        string screen = OpenLearn();
        Assert.That(screen, Does.Not.Contain("배운 지식"));
        Assert.That(screen, Does.Contain("> [ ] 터미널 지식").And.Contain("  [ ] 자료구조"));
        Assert.That(GetDetail(), Does.Contain("코드 50 + 돈 10"));
        Assert.That(screen, Does.Not.Contain("알고리즘"));
    }

    [TestCase(KnowledgeType.Terminal, "pane 2개, upgrade RAM·마우스 해금")]
    [TestCase(KnowledgeType.DataStructure, "빌드 필요 코드 -15%")]
    [TestCase(KnowledgeType.GameDesign, "upgrade 기획·사내 스터디 해금")]
    [TestCase(KnowledgeType.QualityAssurance, "debug, upgrade QA 해금")]
    [TestCase(KnowledgeType.Refactoring, "키당 코드 ×1.25, 기술 부채 시작, upgrade 모듈화·코드 리뷰·크런치 모드 해금")]
    [TestCase(KnowledgeType.MachineLearning, "learn AI 해금")]
    [TestCase(KnowledgeType.Coffee, "카페인 버프, upgrade 인체공학 의자·에스프레소 머신 해금")]
    public void Effect_ShowsValueAndUnlockedUpgrades(KnowledgeType type, string expected)
    {
        KnowledgeBalance knowledge = _state.Balance.Knowledge.First(item => item.Type == type);
        Assert.That(KnowledgeText.GetEffect(knowledge, _state.Balance), Is.EqualTo(expected));
    }

    [Test]
    public void Learn_SpendsCostAndAppliesEffect()
    {
        _state.Add(ResourceType.Code, 200d);
        _state.Add(ResourceType.Money, 60d);
        double codePerKey = _state.CodePerKey;
        OpenLearn();
        Choose("코딩 능력");

        AssertAmount(ResourceType.Code, 50d);
        AssertAmount(ResourceType.Money, 10d);
        Assert.That(_state.CodePerKey, Is.EqualTo(codePerKey * 2d).Within(Tolerance));

        // 화면을 바로 다시 그리고, 배운 지식은 맨 아래로 내려가고 다음 지식이 나타남
        string screen = GetScreen();
        Assert.That(screen, Does.Contain("학습 완료: 코딩 능력"));
        Assert.That(screen, Does.Contain("[ ] 커피 지식\n  [v] 코딩 능력\n="));
        Assert.That(screen, Does.Contain("\n  [ ] 딥 워크"));

        // 이어서 배울 수 있게 다음 항목을 고른 상태로 둠
        Assert.That(screen, Does.Contain("> [ ] 게임 디자인"));
    }

    [Test]
    public void Learn_WithoutEnoughResources_ShowsShortage()
    {
        _state.Add(ResourceType.Code, 100d);
        OpenLearn();
        Choose("터미널 지식");

        Assert.That(_state.HasKnowledge(KnowledgeType.Terminal), Is.False);
        AssertAmount(ResourceType.Code, 100d);
        Assert.That(GetScreen(), Does.Contain("재화가 부족합니다: 돈"));
    }

    [Test]
    public void List_ColorsItemsByState()
    {
        // 배운 것은 초록색, 살 수 있으면 흰색, 재화가 모자라면 회색
        _state.AddKnowledge(KnowledgeType.DataStructure);
        _state.Add(ResourceType.Code, 300d);
        OpenLearn();
        Assert.That(GetLine("자료구조"), Does.Contain("<color=#3FB950>[v]"));
        Assert.That(GetLine("게임 디자인"), Does.Contain("<color=#FFFFFF>[ ]"));
        Assert.That(GetLine("터미널 지식"), Does.Contain("<color=#6E7681>["));

        // 알고리즘의 코드 3,000은 처음 한계치보다 커서 빨간색이고, HDD로 늘리면 회색
        Assert.That(GetLine("알고리즘"), Does.Contain("<color=#F85149>["));
        Choose("알고리즘");
        Assert.That(GetScreen(), Does.Contain("용량이 부족합니다: 코드"));
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _session.Tick(0.2f);
        Assert.That(GetLine("알고리즘"), Does.Contain("<color=#6E7681>["));
    }

    [Test]
    public void Arrows_MoveSelectionAndShowDetail()
    {
        OpenLearn();
        Assert.That(_session.StatusText, Is.EqualTo("learn  0 / 27  ↑ / ↓ 이동  Enter 해금"));
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(GetDetail(), Does.Contain("재화 부족: 코드, 돈").And.Contain("pane 2개"));

        // 맨 위에서 ↑를 눌러도 그대로이고, ↓는 한 칸씩 내려가 끝에서 멈춤
        _session.HandleKey(Key.UpArrow);
        Assert.That(GetScreen(), Does.Contain("> [ ] 터미널 지식"));
        _session.HandleKey(Key.DownArrow);
        Assert.That(GetScreen(), Does.Contain("> [ ] 코딩 능력"));
        Assert.That(GetDetail(), Does.Contain("키당 코드 ×2").And.Not.Contain("pane 2개"));
        for (int i = 0; i < 10; i++)
        {
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetScreen(), Does.Contain("> [ ] 자료구조"));

        // Enter의 안내는 다른 항목으로 옮기면 사라짐
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("용량이 부족합니다: 코드"));
        _session.HandleKey(Key.UpArrow);
        Assert.That(GetScreen(), Does.Not.Contain("부족합니다"));
    }

    [Test]
    public void Learn_LastItem_SelectsPreviousAvailable()
    {
        // 바로 아래가 배운 지식이면 위의 배울 수 있는 지식을 고름
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (knowledge.Type is not (KnowledgeType.Terminal or KnowledgeType.GameDesign))
            {
                _state.AddKnowledge(knowledge.Type);
            }
        }

        _state.Add(ResourceType.Code, 350d);
        _state.Add(ResourceType.Money, 10d);
        OpenLearn();
        Choose("게임 디자인");
        Assert.That(GetScreen(), Does.Contain("> [ ] 터미널 지식"));

        // 마지막 하나까지 배우면 목록의 첫 항목을 고름
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("> [v] 터미널 지식").And.Contain("학습 완료: 터미널 지식"));
    }

    [Test]
    public void SmallPane_KeepsSelectionAndDetailVisible()
    {
        // 26개를 모두 배워 목록이 화면보다 길어도 고른 지식과 상세 내용이 한 화면에 들어감
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            _state.AddKnowledge(knowledge.Type);
        }

        _session.Columns = 34;
        _session.Rows = 16;
        OpenLearn();
        Assert.That(_session.StatusText, Is.EqualTo("Enter 해금"));
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            Assert.That(GetScreen(), Does.Contain($"> [v] {knowledge.DisplayName}\n"));
            Assert.That(GetDetail(), Does.Contain("해금 완료"));
            Assert.That(_session.ScreenLines.Count, Is.LessThanOrEqualTo(16));
            foreach (string line in GetScreen().Split('\n'))
            {
                Assert.That(MeasureLine(line), Is.LessThanOrEqualTo(34), line);
            }

            _session.HandleKey(Key.DownArrow);
        }
    }

    [Test]
    public void Learn_CodingPower_KeepsMinimum()
    {
        // 코딩력 1에서 0.3을 내면 0.7이 남고, 0.35에서는 최소값 0.1 때문에 살 수 없음
        _state.AddKnowledge(KnowledgeType.DataStructure);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.Add(ResourceType.Code, 3000d);
        _state.Add(ResourceType.KnowHow, 16d);
        _state.TrySpend(new[] { new ResourceAmount(ResourceType.CodingPower, 0.65d) });
        OpenLearn();
        Choose("알고리즘");
        Assert.That(GetScreen(), Does.Contain("재화가 부족합니다: 코딩력"));

        _state.Add(ResourceType.CodingPower, 0.65d);
        Choose("알고리즘");
        Assert.That(_state.HasKnowledge(KnowledgeType.Algorithm), Is.True);
        AssertAmount(ResourceType.CodingPower, 0.7d);
    }

    [Test]
    public void Learn_SameKnowledgeInTwoPanes_PaysOnce()
    {
        _state.Add(ResourceType.Code, 400d);
        TerminalSession other = new(new CommandShell(_state), _fileSystem);
        OpenLearn();
        other.Submit("./bin/learn");
        other.HandleKey(Key.DownArrow);
        other.HandleKey(Key.DownArrow);
        Choose("게임 디자인");
        AssertAmount(ResourceType.Code, 100d);

        // 다른 pane의 화면은 아직 갱신되기 전이라 게임 디자인을 고른 상태
        _state.Add(ResourceType.Code, 300d);
        other.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Code, 400d);
        Assert.That(string.Join("\n", other.ScreenLines), Does.Contain("이미 배운 지식입니다"));
    }

    [Test]
    public void Tick_RefreshesAffordableCosts()
    {
        // 재화 값은 위에 보이지 않고, 살 수 있게 되면 회색에서 흰색으로 바뀜
        OpenLearn();
        Assert.That(GetLine("터미널 지식"), Does.Contain("#6E7681"));
        _state.Add(ResourceType.Code, 123d);
        _state.Add(ResourceType.Money, 10d);
        _session.Tick(0.2f);
        Assert.That(GetLine("터미널 지식"), Does.Contain("#FFFFFF"));
        Assert.That(GetScreen(), Does.Not.Contain("코드 123"));
    }

    [Test]
    public void Unlock_NeedsAllPrerequisites()
    {
        // 게임 디자인을 배우면 포맷하기 전에도 마케팅이 보임
        _state.AddKnowledge(KnowledgeType.GameDesign);
        Assert.That(OpenLearn(), Does.Contain("마케팅"));

        // CI/CD는 Git, QA 지식, 리팩터링을 모두 배워야 보임
        _state.AddKnowledge(KnowledgeType.DataStructure);
        _state.AddKnowledge(KnowledgeType.DesignPattern);
        _state.AddKnowledge(KnowledgeType.Git);
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Not.Contain("CI/CD"));
        _state.AddKnowledge(KnowledgeType.Refactoring);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Contain("CI/CD"));
    }

    [Test]
    public void AllKnowledge_CanBeLearnedInOrder()
    {
        // 보이는 순서대로 배워 나가면 모든 지식이 목록에 나타남
        UnlockRules rules = new(_state);
        while (_state.Balance.Knowledge.FirstOrDefault(item =>
            !_state.HasKnowledge(item.Type) && rules.IsKnowledgeUnlocked(item)) is { } next)
        {
            _state.AddKnowledge(next.Type);
        }

        int count = _state.Balance.Knowledge.Count;
        string screen = OpenLearn();
        Assert.That(Regex.Matches(screen, @"\[v\]").Count, Is.EqualTo(count));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("이미 배운 지식입니다"));
    }

    [TestCase(34)]
    [TestCase(71)]
    public void NarrowPane_LinesFit(int columns)
    {
        // 비용과 효과가 긴 항목까지 보이도록 일부만 배움
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (knowledge.Type is not (KnowledgeType.MachineLearning or KnowledgeType.ArtificialIntelligence
                or KnowledgeType.DeepWork or KnowledgeType.Refactoring or KnowledgeType.CommunityManagement
                or KnowledgeType.ContinuousIntegration or KnowledgeType.GameEngine))
            {
                _state.AddKnowledge(knowledge.Type);
            }
        }

        _session.Columns = columns;
        string screen = OpenLearn();
        Assert.That(screen, Does.Contain("머신러닝 지식"));
        foreach (string line in GetScreen().Split('\n'))
        {
            Assert.That(MeasureLine(line), Is.LessThanOrEqualTo(columns), line);
        }
    }

    [Test]
    public void TerminalKnowledge_AddsPaneAndReadmeGuide()
    {
        Assert.That(_state.PaneCapacity, Is.EqualTo(1));
        Assert.That(_fileSystem.Readme.Content, Does.Not.Contain("[화면 분할]"));

        _state.AddKnowledge(KnowledgeType.Terminal);
        _installer.Update();
        Assert.That(_state.PaneCapacity, Is.EqualTo(2));
        Assert.That(_fileSystem.Readme.Content, Does.Contain("[화면 분할]"));
    }

    // 글자가 들어간 화면 줄을 찾는다
    private string GetLine(string text)
    {
        return _session.ScreenLines.First(line => line.Contains(text));
    }

    // 마지막 구분선 아래의 상세 내용을 돌려준다
    private string GetDetail()
    {
        string screen = Regex.Replace(GetScreen(), "<pos=[^>]*>", " ");
        return screen.Substring(screen.LastIndexOf('=') + 1);
    }

    private string OpenLearn()
    {
        _session.Submit("./bin/learn");
        return GetScreen();
    }

    // 맨 위에서부터 내려가 이름이 같은 지식을 고르고 Enter를 누른다
    private void Choose(string name)
    {
        int count = _state.Balance.Knowledge.Count;
        for (int i = 0; i < count; i++)
        {
            _session.HandleKey(Key.UpArrow);
        }

        for (int i = 0; i < count && !Regex.IsMatch(GetScreen(), $@"> \[.\] {name}\n"); i++)
        {
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetScreen(), Does.Match($@"> \[.\] {name}\n"));
        _session.HandleKey(Key.Enter);
    }

    // 색 태그를 뺀 화면을 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?color[^>]*>", string.Empty);
    }

    private void AssertAmount(ResourceType type, double expected)
    {
        Assert.That(_state.GetAmount(type), Is.EqualTo(expected).Within(Tolerance));
    }

    // 칸 태그가 있으면 그 칸부터 센 줄의 폭을 구한다
    private static int MeasureLine(string line)
    {
        Match tag = Regex.Match(line, @"^(.*)<pos=([\d.]+)em>(.*)$");
        return tag.Success
            ? (int)System.Math.Round(double.Parse(tag.Groups[2].Value) / TerminalColumns.CharacterWidth)
                + TerminalColumns.Measure(tag.Groups[3].Value)
            : TerminalColumns.Measure(line);
    }
}
