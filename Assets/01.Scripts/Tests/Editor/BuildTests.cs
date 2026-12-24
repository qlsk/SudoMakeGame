using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// 빌드 계산이 GDD와 맞는지, build 프로그램이 코드를 내고 결과를 주는지 확인하는 테스트
public class BuildTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private CommandShell _shell;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // stats를 실행해 build가 열리고 인디까지 고를 수 있는 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
        _state.Add(ResourceType.Code, 400d);
        _state.Add(ResourceType.Fans, 15d);
        _state.MarkStatsRun();
        _fileSystem = new VirtualFileSystem();
        _shell = new CommandShell(_state);
        _session = new TerminalSession(_shell, _fileSystem);
        new ProgramInstaller(_state, _fileSystem).Update();
    }

    [Test]
    public void Result_MultipliesAmountAndRate()
    {
        Assert.That(GetResult(GameScale.Mini).Packages, Is.EqualTo(1));

        // GDD 3.3 예시: 기본 10 × 획득량 2.20 × 획득률 1.20 = 26.4
        _state.RaiseSkill(SkillType.BuildScript, 3);
        _state.RaiseSkill(SkillType.MultiPlatform);
        Assert.That(GetResult(GameScale.Indie).Packages, Is.EqualTo(26));

        // 모두 최대: 600 × 5 × 2 × 7 = 42,000
        _state.RaiseSkill(SkillType.BuildScript, 10);
        _state.RaiseSkill(SkillType.MultiPlatform, 5);
        _state.RaiseSkill(SkillType.GoldMaster, 5);
        BuildResult result = new(_state, GetScale(GameScale.TripleA), true);
        Assert.That(result.Packages, Is.EqualTo(42000));
    }

    [Test]
    public void Seconds_ShrinkWithCpu()
    {
        Assert.That(BuildJob.GetSeconds(_state, GetScale(GameScale.Indie)), Is.EqualTo(20d).Within(Tolerance));
        _state.RaiseSkill(SkillType.Cpu, 2);
        Assert.That(BuildJob.GetSeconds(_state, GetScale(GameScale.Indie)), Is.EqualTo(12.8d).Within(Tolerance));
    }

    [Test]
    public void Critical_IsRolledOncePerBuild()
    {
        // 최대 30%이므로 1,000번이면 300번 근처
        _state.RaiseSkill(SkillType.CompilerOptimization, 5);
        _state.Add(ResourceType.Code, 30000d);
        int criticals = 0;
        for (int i = 0; i < 1000; i++)
        {
            Assert.That(BuildJob.TryStart(_state, GetScale(GameScale.Mini), out BuildJob job), Is.True);
            _state.Tick(5d);
            Assert.That(job.Result.Packages, Is.EqualTo(job.Result.IsCritical ? 2 : 1));
            criticals += job.Result.IsCritical ? 1 : 0;
        }

        Assert.That(criticals, Is.InRange(250, 350));
    }

    [TestCase(14d, 1)]
    [TestCase(15d, 2)]
    [TestCase(2500d, 3)]
    [TestCase(100000d, 4)]
    public void Scales_UnlockWithFans(double fans, int expected)
    {
        GameState state = new(_state.Balance);
        state.Add(ResourceType.Fans, fans);
        Assert.That(_state.Balance.Scales.Count(new UnlockRules(state).IsScaleUnlocked), Is.EqualTo(expected));
    }

    [Test]
    public void Program_StartsRightAfterNumberAndGivesPackages()
    {
        _session.Submit("./bin/build");
        _session.Submit("2");
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(100d));
        Assert.That(_state.CurrentBuild, Is.Not.Null);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(_session.StatusText, Does.Contain("인디 0%"));

        _state.Tick(10d);
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Does.Contain("인디 50%"));

        _state.Tick(10d);
        _session.Tick(0.1f);
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(10d));
        Assert.That(_state.BuildCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("인디 빌드 완료\n패키지 10개 (기본 10)"));
        Assert.That(_fileSystem.GetBuildLog(), Does.StartWith("make indie").And.EndsWith("Build succeeded: indie"));
    }

    [Test]
    public void Typing_ShortensBuildAndFillsFlowWithoutCode()
    {
        // 인디 20초를 키 1번에 0.25초씩 줄임
        _session.Submit("./bin/build");
        _session.Submit("2");
        double code = _state.GetAmount(ResourceType.Code);
        for (int i = 0; i < 40; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_state.CurrentBuild.RemainingSeconds, Is.EqualTo(10d).Within(Tolerance));
        Assert.That(_session.StatusText, Does.Contain("인디 50%"));
        Assert.That(_state.Flow, Is.EqualTo(40d));
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(40));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(code));

        // 가만히 있어도 진행되고, 키로 끝내면 바로 결과가 보임
        _state.Tick(9.75d);
        _session.HandleKey(Key.A);
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(10d));
        Assert.That(GetScreen(), Does.Contain("인디 빌드 완료"));
    }

    [Test]
    public void HotReload_ShortensBuildOnCodeCritical()
    {
        // 배우기 전에는 크리티컬이 터져도 그대로
        _state.RaiseSkill(SkillType.Intuition, 5);
        Assert.That(BuildJob.TryStart(_state, GetScale(GameScale.Indie), out BuildJob job), Is.True);
        CountCriticals(20);
        Assert.That(job.RemainingSeconds, Is.EqualTo(20d).Within(Tolerance));

        // 2레벨은 크리티컬 1번에 0.2초
        _state.RaiseSkill(SkillType.HotReload, 2);
        int criticals = CountCriticals(50);
        Assert.That(criticals, Is.GreaterThan(0));
        Assert.That(job.RemainingSeconds, Is.EqualTo(20d - criticals * 0.2d).Within(Tolerance));

        // 크리티컬만으로도 빌드가 끝나고, 빌드가 없으면 아무 일도 없음
        CountCriticals(400);
        Assert.That(job.IsCompleted, Is.True);
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(10d));
        Assert.That(_state.BuildCount, Is.EqualTo(1));
    }

    [Test]
    public void Ci_RepeatsSameScaleUntilCodeRunsOut()
    {
        // 가진 코드 400을 다 쓸 때까지 인디를 이어서 빌드
        _state.RaiseSkill(SkillType.ContinuousIntegration);
        double cost = GetScale(GameScale.Indie).RequiredCode;
        int builds = (int)(400d / cost);
        _session.Submit("./bin/build");
        Assert.That(Strip(GetScreen()), Does.Contain("CI 켜짐"));
        _session.Submit("2");
        for (int i = 1; i < builds; i++)
        {
            FinishBuild();
            Assert.That(_state.CurrentBuild.Scale.Scale, Is.EqualTo(GameScale.Indie));
            Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(400d - cost * (i + 1)));

            // 앞 빌드의 결과가 다음 빌드의 로그 위에 남음
            Assert.That(GetScreen(), Does.Contain("인디 빌드 완료").And.Contain("패키지 10개"));
        }

        // 코드가 모자라면 시작하지 않고 규모 목록으로 돌아감
        FinishBuild();
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.BuildCount, Is.EqualTo(builds));
        Assert.That(GetScreen(), Does.Contain("인디 빌드 완료").And.Contain("코드가 부족합니다."));
    }

    [Test]
    public void Ci_TogglesWithLetterAndStopsOnExit()
    {
        // 배우기 전에는 표시하지 않고 C도 받지 않음
        _session.Submit("./bin/build");
        _session.Submit("c");
        Assert.That(GetScreen(), Does.Contain("사이의 번호를 입력하세요.").And.Not.Contain("CI "));
        Assert.That(_state.IsCiEnabled, Is.True);

        // 빌드가 도는 동안 다른 pane에서 끄면 다음 빌드를 시작하지 않음
        _state.RaiseSkill(SkillType.ContinuousIntegration);
        _session.Submit("1");
        TerminalSession other = new(_shell, _fileSystem);
        other.Submit("./bin/build");
        other.Submit("C");
        Assert.That(Strip(string.Join("\n", other.ScreenLines)), Does.Contain("CI 꺼짐"));
        FinishBuild();
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(Strip(GetScreen()), Does.Contain("CI 꺼짐"));

        // 다시 켜면 이 pane의 목록도 바뀜
        other.Submit("c");
        _session.Tick(1f);
        Assert.That(Strip(GetScreen()), Does.Contain("CI 켜짐"));

        // build를 나가면 이어지지 않음
        _session.Submit("1");
        _session.InterruptProgram();
        _state.Tick(10d);
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.BuildCount, Is.EqualTo(1));
    }

    [Test]
    public void Finish_IgnoresKeysForOneSecond()
    {
        _session.Submit("./bin/build");
        _session.Submit("1");
        _state.Tick(5d);
        _session.Tick(0.1f);

        // 이어서 치던 키는 번호로도 총 타이핑으로도 세지 않음
        Assert.That(_session.IsLineInputEnabled, Is.False);
        _session.HandleKey(Key.Digit1);
        _session.Submit("1");
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(0));

        _session.Tick(0.9f);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        _session.Tick(0.2f);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(GetScreen(), Does.Contain("미니게임 빌드 완료"));
        _session.Submit("1");
        Assert.That(_state.CurrentBuild, Is.Not.Null);
    }

    [Test]
    public void Critical_PausesThenRollsPackages()
    {
        // 인디 10개 × 크리티컬 2.00
        _session.Rows = 40;
        FinishCriticalBuild();
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(20d));
        Assert.That(GetScreen(), Does.Contain("100%").And.Not.Contain("CRITICAL!"));

        // 멈춘 동안 코드가 바뀌거나 키를 쳐도 화면이 넘어가지 않음
        _state.Add(ResourceType.Code, 50d);
        _session.HandleKey(Key.A);
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Not.Contain("CRITICAL!"));

        // 0.3초 뒤에 흔들리며 결과가 뜨고 0.5초 동안 숫자가 올라감
        int shakes = 0;
        _session.ShakeRequested += (_, _) => shakes++;
        _session.Tick(0.21f);
        Assert.That(shakes, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("CRITICAL! 패키지 0개").And.Contain("|_| |___"));
        _session.Tick(0.25f);
        Assert.That(GetScreen(), Does.Contain("CRITICAL! 패키지 10개"));
        _session.Tick(0.25f);
        Assert.That(GetScreen(), Does.Contain("CRITICAL! 패키지 20개 (기본 10 × 크리티컬 2.00)"));

        // 좁아지면 큰 글자를 빼고, 1초가 지나면 다시 번호를 받음
        _session.Columns = 34;
        _session.Tick(0.3f);
        Assert.That(GetScreen(), Does.Contain("CRITICAL! 패키지 20개").And.Not.Contain("|_| |___"));
        Assert.That(_session.IsLineInputEnabled, Is.True);
        _session.Submit("9");
        Assert.That(GetScreen(), Does.Contain("사이의 번호를 입력하세요.").And.Not.Contain("CRITICAL!"));
    }

    [Test]
    public void Critical_WithCiContinuesAfterPause()
    {
        _state.RaiseSkill(SkillType.ContinuousIntegration);
        _state.Add(ResourceType.Code, 100000d);
        FinishCriticalBuild();
        Assert.That(_state.CurrentBuild, Is.Null);
        _session.Tick(0.3f);
        Assert.That(_state.CurrentBuild, Is.Not.Null);
        Assert.That(GetScreen(), Does.Contain("CRITICAL! 패키지 20개"));

        // 멈춘 동안 나가면 다음 빌드를 시작하지 않음
        FinishCriticalBuild();
        _session.InterruptProgram();
        _session.Tick(1f);
        Assert.That(_state.CurrentBuild, Is.Null);
    }

    [Test]
    public void Program_ShowsMultipliersAndCritical()
    {
        _state.RaiseSkill(SkillType.BuildScript, 5);
        _state.RaiseSkill(SkillType.MultiPlatform);
        BuildResult normal = new(_state, GetScale(GameScale.Indie));
        BuildResult critical = new(_state, GetScale(GameScale.Indie), true);
        Assert.That(FormatResult(normal), Does.EndWith("패키지 36개 (기본 10 × 획득량 3.00 × 획득률 1.20)"));
        Assert.That(FormatResult(critical), Does.EndWith(
            "CRITICAL! 패키지 72개 (기본 10 × 획득량 3.00 × 획득률 1.20 × 크리티컬 2.00)"));
    }

    [Test]
    public void Program_NotEnoughCode_KeepsCode()
    {
        _state.TrySpend(new ResourceAmount(ResourceType.Code, 200d));
        _session.Submit("./bin/build");
        _session.Submit("2");
        Assert.That(GetScreen(), Does.Contain("코드가 부족합니다. (필요 300 / 보유 200)"));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(200d));
        Assert.That(_state.CurrentBuild, Is.Null);

        // 없는 번호도 코드를 쓰지 않음
        _session.Submit("3");
        Assert.That(GetScreen(), Does.Contain("1부터 2 사이의 번호를 입력하세요."));
    }

    [Test]
    public void Program_AllowsOnlyOneBuildAcrossPanes()
    {
        _session.Submit("./bin/build");
        _session.Submit("1");
        double code = _state.GetAmount(ResourceType.Code);

        TerminalSession other = new(_shell, _fileSystem);
        other.Submit("./bin/build");
        other.Submit("1");
        Assert.That(string.Join("\n", other.ScreenLines), Does.Contain("이미 빌드 중입니다."));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(code));

        // 다른 pane을 나가도 하던 빌드는 그대로
        other.InterruptProgram();
        Assert.That(_state.CurrentBuild, Is.Not.Null);
    }

    [Test]
    public void Program_InterruptRefundsCode()
    {
        _session.Submit("./bin/build");
        _session.Submit("2");
        _state.Tick(5d);
        _session.InterruptProgram();
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(400d));
        Assert.That(_state.TotalCode, Is.EqualTo(400d));
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.BuildCount, Is.EqualTo(0));
        Assert.That(_session.OutputLines.Last(), Does.Contain("코드를 돌려받았습니다"));
    }

    [Test]
    public void Scales_FollowCodeChanges()
    {
        _session.Submit("./bin/build");
        Assert.That(GetScreen(), Does.Contain("보유 코드 400"));
        _state.Add(ResourceType.Code, 23d);
        Assert.That(GetScreen(), Does.Contain("보유 코드 423"));

        // 나간 뒤에는 알림을 받지 않음
        _session.InterruptProgram();
        Assert.DoesNotThrow(() => _state.Add(ResourceType.Code, 1d));
        Assert.That(_session.ScreenLines, Is.Empty);
    }

    // 크리티컬이 터질 때까지 인디 빌드를 반복하고, 터진 빌드가 멈춰 있는 화면에서 끝낸다
    private void FinishCriticalBuild()
    {
        _state.RaiseSkill(SkillType.CompilerOptimization, 5);
        _state.Add(ResourceType.Code, 100000d);
        for (int i = 0; i < 300; i++)
        {
            if (!_session.IsProgramRunning)
            {
                _session.Submit("./bin/build");
            }

            if (_state.CurrentBuild == null)
            {
                _session.Tick(1.1f);
                _session.Submit("2");
            }

            _state.TrySpend(new ResourceAmount(ResourceType.Package, _state.GetAmount(ResourceType.Package)));
            BuildJob job = _state.CurrentBuild;
            _state.Tick(job.RemainingSeconds);
            _session.Tick(0.01f);
            if (job.Result.IsCritical)
            {
                return;
            }
        }

        Assert.Fail("크리티컬이 한 번도 터지지 않았습니다.");
    }

    // 진행 중인 빌드를 끝까지 진행하고 화면에 반영한다
    private void FinishBuild()
    {
        _state.Tick(_state.CurrentBuild.RemainingSeconds);
        _session.Tick(0.1f);
    }

    // code에서 키를 치고 터진 크리티컬을 센다
    private int CountCriticals(int keys)
    {
        return Enumerable.Range(0, keys).Count(_ => _state.WriteCode().IsCritical);
    }

    private GameScaleBalance GetScale(GameScale scale)
    {
        return _state.Balance.Scales.Single(item => item.Scale == scale);
    }

    private BuildResult GetResult(GameScale scale)
    {
        return new BuildResult(_state, GetScale(scale));
    }

    private static string FormatResult(BuildResult result)
    {
        List<string> lines = new();
        BuildScreen.AddResult(lines, result);
        return Strip(string.Join("\n", lines));
    }

    private string GetScreen()
    {
        return Strip(string.Join("\n", _session.ScreenLines));
    }

    private static string Strip(string text)
    {
        return Regex.Replace(text, "</?color[^>]*>", string.Empty);
    }
}
