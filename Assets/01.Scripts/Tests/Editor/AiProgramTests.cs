using System;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// ai의 명령어와 업무 화면이 맞게 동작하는지 확인하는 테스트
public class AiProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private CommandShell _shell;
    private TerminalSession _session;
    private bool _hasPaneRoom;

    [SetUp]
    public void SetUp()
    {
        // AI 지식을 배워 ai가 열린 상태에서 시작
        CreateGame(0.99d);
    }

    [Test]
    public void Buy_ShowsResultAndReason()
    {
        _session.Submit("./ai");
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("부족: 돈, 연구"));

        BuyAgents(2);
        Assert.That(GetScreen(), Does.Contain("2 / 2 (대기 2)").And.Contain("보유 2명"));
        _session.Submit("buy");
        Assert.That(GetScreen(), Does.Contain("upgrade RAM 필요"));
    }

    [TestCase("assign", "사용법: assign")]
    [TestCase("assign build", "사용법: assign")]
    [TestCase("assign cook 1", "사용법: assign")]
    [TestCase("assign build -1", "사용법: assign")]
    [TestCase("assign build 3", "대기 중인 Agent가 부족합니다")]
    [TestCase("run", "알 수 없는 명령어입니다")]
    public void InvalidCommand_ShowsGuide(string line, string expected)
    {
        BuyAgents(2);
        _session.Submit(line);
        Assert.That(GetScreen(), Does.Contain(expected));
        Assert.That(_state.Agents.AssignedCount, Is.EqualTo(0));
    }

    [Test]
    public void Assign_NeedsPaneRoomOnlyForNewTask()
    {
        BuyAgents(2);
        _hasPaneRoom = false;
        _session.Submit("assign build 1");
        Assert.That(GetScreen(), Does.Contain("화면 자리가 없습니다"));
        Assert.That(_state.Agents.AssignedCount, Is.EqualTo(0));

        // 이미 pane이 있는 업무는 자리가 없어도 늘릴 수 있음
        _hasPaneRoom = true;
        _session.Submit("assign build 1");
        _hasPaneRoom = false;
        _session.Submit("assign build 2");
        Assert.That(_state.Agents.GetAssigned(AgentTask.Build), Is.EqualTo(2));
        _session.Submit("assign build 0");
        Assert.That(_state.Agents.AssignedCount, Is.EqualTo(0));
    }

    [TestCase(145)]
    [TestCase(71)]
    [TestCase(34)]
    public void Screen_FitsInColumns(int columns)
    {
        _session.Columns = columns;
        AddLevels(UpgradeType.Ram, 4);
        AddLevels(UpgradeType.Gpu, 3);
        BuyAgents(6);
        _state.Bugs.Create(false);
        _state.Add(ResourceType.Money, 100000d);
        foreach (AgentTask task in Enum.GetValues(typeof(AgentTask)))
        {
            _session.Submit($"assign {AgentText.GetCommand(task)} 1");
        }

        _state.Add(ResourceType.Code, 100d);
        Advance(2f);
        foreach (string line in _session.ScreenLines)
        {
            // 명령어 결과는 줄이 바뀌어도 되므로 표와 현황만 확인
            string plain = Regex.Replace(line, "</?(color|noparse)[^>]*>", string.Empty);
            if (!plain.Contains("배치했습니다"))
            {
                AssertFits(plain, columns);
            }
        }
    }

    [Test]
    public void BuildPane_ShowsHallucinationAndWritesLog()
    {
        // 난수가 0이면 항상 할루시네이션
        CreateGame(0d);
        BuyAgents(1);
        _state.Add(ResourceType.Money, 100000d);
        _state.Add(ResourceType.Code, 30d);
        TerminalSession pane = OpenAgentPane(AgentTask.Build);
        _session.Submit("assign build 1");
        for (int i = 0; i < 25; i++)
        {
            _state.Tick(1d);
            pane.Tick(1f);
        }

        string screen = string.Join("\n", pane.ScreenLines);
        Assert.That(screen, Does.Contain("feelings/love.o").And.Contain("할루시네이션으로 품질이"));
        Assert.That(screen, Does.Not.Contain("노하우"));
        Assert.That(pane.StatusText, Does.Contain("AI 빌드 1명").And.Contain("코드 부족"));
        string log = _fileSystem.Root.GetChild("build.log").Content;
        Assert.That(log, Is.EqualTo("make minigame\nBuild succeeded: minigame"));

        // 화면을 닫은 뒤에는 기록하지 않음
        pane.InterruptProgram();
        _state.Add(ResourceType.Code, 30d);
        Advance(30f);
        Assert.That(_fileSystem.Root.GetChild("build.log").Content, Is.EqualTo(log));
    }

    [Test]
    public void OtherPanes_ShowWork()
    {
        AddLevels(UpgradeType.Ram, 2);
        BuyAgents(3);
        _state.Add(ResourceType.Money, 990000d);
        _state.Add(ResourceType.Package, 2d);
        AddLevels(UpgradeType.Gpu, 5);
        Bug bug = _state.Bugs.Create(false);
        TerminalSession code = OpenAgentPane(AgentTask.Coding);
        TerminalSession release = OpenAgentPane(AgentTask.Release);
        TerminalSession debug = OpenAgentPane(AgentTask.Debugging);
        foreach (string name in new[] { "code", "release", "debug" })
        {
            _session.Submit($"assign {name} 1");
        }

        // 속도 2배이므로 배포는 5분, 치명 버그는 40초
        _state.Tick(300d);
        foreach (TerminalSession pane in new[] { code, release, debug })
        {
            pane.Tick(1f);
        }

        Assert.That(string.Join("\n", code.ScreenLines), Does.Contain("main.c"));
        Assert.That(string.Join("\n", release.ScreenLines), Does.Contain("배포 2개"));
        Assert.That(string.Join("\n", debug.ScreenLines), Does.Contain($"#{bug.Id} 수정 완료"));
        Assert.That(debug.StatusText, Does.Contain("버그 없음"));
    }

    // 난수를 고정한 게임을 만든다
    private void CreateGame(double roll)
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new FixedRandom(roll));
        _state.AddKnowledge(KnowledgeType.Terminal);
        _state.AddKnowledge(KnowledgeType.ArtificialIntelligence);
        _fileSystem = new VirtualFileSystem();
        new ProgramInstaller(_state, _fileSystem).Update();
        _hasPaneRoom = true;
        _shell = new CommandShell(_state, () => _hasPaneRoom);
        _session = new TerminalSession(_shell, _fileSystem) { Columns = 145 };
    }

    // 업무 화면을 띄운 세션을 만든다
    private TerminalSession OpenAgentPane(AgentTask task)
    {
        TerminalSession pane = new(_shell, _fileSystem);
        pane.StartProgram(AgentProgram.Create(_state, task));
        return pane;
    }

    // ai를 열고 Agent를 count명 산다
    private void BuyAgents(int count)
    {
        if (!_session.IsProgramRunning)
        {
            _session.Submit("./ai");
        }

        for (int i = 0; i < count; i++)
        {
            foreach (ResourceAmount cost in _state.Agents.GetCosts())
            {
                _state.Add(cost.Type, cost.Amount - _state.GetAmount(cost.Type));
            }

            _session.Submit("buy");
        }

        Assert.That(_state.Agents.Count, Is.EqualTo(count));
    }

    private void AddLevels(UpgradeType type, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.AddUpgradeLevel(type);
        }
    }

    private void Advance(float seconds)
    {
        _state.Tick(seconds);
        _session.Tick(seconds);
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

    // 항상 같은 값이 나오는 난수
    private class FixedRandom : Random
    {
        private readonly double _value;

        public FixedRandom(double value)
        {
            _value = value;
        }

        public override double NextDouble()
        {
            return _value;
        }
    }
}
