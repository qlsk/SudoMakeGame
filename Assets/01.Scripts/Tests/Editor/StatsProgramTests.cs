using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// stats 화면이 해금된 항목과 현재 값을 맞게 보여 주는지 확인하는 테스트
public class StatsProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 두 문서를 읽고 코드를 하나 얻은 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        VirtualFileSystem fileSystem = new();
        _session = new TerminalSession(new CommandShell(_state), fileSystem);
        _session.Submit("cat docs/README.txt docs/GUIDE.txt");
        _state.WriteCode();
        new ProgramInstaller(_state, fileSystem).Update();
    }

    [Test]
    public void Start_ShowsOnlyUnlockedItems()
    {
        string screen = OpenStats();
        Assert.That(screen, Does.Contain("총 타이핑 1").And.Contain("키당 코드").And.Contain("몰입"));

        // 아직 얻을 수 없는 항목은 이름도 보이지 않음
        foreach (string name in new[] { "패키지", "돈", "팬", "버그", "크리티컬", "자동 타수", "자동 수정", "장비", "/초" })
        {
            Assert.That(screen, Does.Not.Contain(name));
        }

        // 패키지는 첫 빌드, 돈과 팬은 첫 배포 뒤에 보임
        _state.RecordBuild();
        Assert.That(OpenStats(), Does.Contain("패키지").And.Not.Contain("돈"));
        _state.RecordRelease();
        Assert.That(OpenStats(), Does.Contain("돈").And.Contain("판매액 ×1.00"));
    }

    [Test]
    public void Skills_ShowTheirValues()
    {
        _state.RecordRelease();
        _state.Add(ResourceType.Fans, 28400d);
        _state.RaiseSkill(SkillType.Intuition);
        _state.RaiseSkill(SkillType.OpenSourceLibrary);
        _state.RaiseSkill(SkillType.QualityAssurance);
        _state.RaiseSkill(SkillType.ArtificialIntelligence, 2);
        _state.RaiseSkill(SkillType.AutoDebugging, 3);
        _state.RaiseSkill(SkillType.Cpu, 2);
        _state.RaiseSkill(SkillType.Tmux);
        _state.Bugs.Create();
        for (int i = 0; i < 77; i++)
        {
            _state.RecordKeystroke();
        }

        string screen = OpenStats();
        Assert.That(screen, Does.Contain("판매액 ×9.42").And.Contain("버그 1개"));
        Assert.That(screen, Does.Contain("10%").And.Contain("데미지 ×3.00"));
        Assert.That(screen, Does.Contain("자동 수정").And.Contain("0.6타/초"));
        Assert.That(screen, Does.Contain("2.0타/초").And.Contain("<color=#3FB950>+2/초"));
        Assert.That(screen, Does.Contain("[############----]").And.Contain("78 / 100").And.Contain("코드 ×1.39"));
        Assert.That(screen, Does.Contain("CPU Lv.2  빌드 시간 -36%").And.Contain("tmux Lv.1  pane 3개"));
    }

    [Test]
    public void Tick_RefreshesValues()
    {
        OpenStats();
        _state.Add(ResourceType.Code, 499d);
        _session.Tick(0.15f);
        Assert.That(GetScreen(), Does.Not.Contain("500"));
        _session.Tick(0.15f);
        Assert.That(GetScreen(), Does.Contain("500"));
    }

    [Test]
    public void NarrowPane_FitsWithoutFrame()
    {
        _session.Columns = 34;
        string screen = OpenStats();
        Assert.That(screen, Does.Contain("코드"));
        Assert.That(screen, Does.Not.Contain("|"));
        Assert.That(screen, Does.Not.Contain("["));
    }

    // stats를 실행하고 화면을 돌려준다
    private string OpenStats()
    {
        _session.InterruptProgram();
        _session.Submit("./bin/stats");
        return GetScreen();
    }

    // 칸 위치 태그를 뺀 화면 전체를 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "<pos=[^>]*>", " ");
    }
}
