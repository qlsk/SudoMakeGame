using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// code 프로그램의 타이핑이 게임 상태와 상태 줄에 반영되는지 확인하는 테스트
public class CodeProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 두 문서를 읽어 열린 ./code를 실행한 상태로 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
        VirtualFileSystem fileSystem = new();
        _session = new TerminalSession(new CommandShell(_state), fileSystem);
        _session.Submit("cat docs/README.txt docs/GUIDE.txt");
        new ProgramInstaller(_state, fileSystem).Update();
        _session.Submit("./bin/code");
    }

    [Test]
    public void HandleKey_GainsCodeAndUpdatesStatus()
    {
        Assert.That(_session.StatusText, Is.EqualTo("코드 0  키당 1"));
        _session.HandleKey(Key.A);
        _session.HandleKey(Key.B);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(2));
        Assert.That(_session.StatusText, Is.EqualTo("코드 2  키당 1.01"));
    }

    [Test]
    public void Status_ChangesOnlyWithValues()
    {
        // 다른 pane이 코드를 얻으면 0.3초 동안 올라가며 반영
        _state.Add(ResourceType.Code, 1234d);
        _session.Tick(0.15f);
        Assert.That(_session.StatusText, Is.EqualTo("코드 617  키당 1"));
        _session.Tick(0.15f);
        Assert.That(_session.StatusText, Is.EqualTo("코드 1.23k  키당 1"));

        // 다른 재화가 바뀌거나 보이는 값이 같으면 다시 그리지 않음
        int changes = 0;
        _session.StatusChanged += () => changes++;
        _state.Add(ResourceType.Money, 5d);
        _state.Add(ResourceType.Code, 0.4d);
        _session.Tick(0.1f);
        Assert.That(changes, Is.EqualTo(0));

        // 키당 코드가 커지면 다시 그림
        _state.RaiseSkill(SkillType.BasicProgramming);
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Is.EqualTo("코드 1.23k  키당 3"));
    }

    [Test]
    public void Status_DropsAtOnceWhenCodeIsSpent()
    {
        _state.Add(ResourceType.Code, 1234d);
        _session.Tick(0.3f);
        _state.TrySpend(new ResourceAmount(ResourceType.Code, 1000d));
        _session.Tick(0.01f);
        Assert.That(_session.StatusText, Is.EqualTo("코드 234  키당 1"));
    }

    [Test]
    public void Critical_ShowsBrieflyInYellow()
    {
        List<float> shakes = new();
        _session.ShakeRequested += (distance, _) => shakes.Add(distance);
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        _state.RaiseSkill(SkillType.Intuition, 5);
        for (int i = 0; i < 100 && !_session.StatusText.Contains("CRITICAL!"); i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_session.StatusText, Does.Contain("<color=#E3B341>CRITICAL! +"));

        // 크리티컬이 터진 키에서만 흔들리고, 데미지를 끝까지 키우면 더 크게 흔들림
        Assert.That(shakes, Is.EqualTo(new[] { 2f }));
        _state.RaiseSkill(SkillType.OpenSourceLibrary, _state.GetSkill(SkillType.OpenSourceLibrary).MaxLevel);
        for (int i = 0; i < 100 && shakes.Count < 2; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(shakes[^1], Is.EqualTo(4f));
        _session.Tick(1f);
        Assert.That(_session.StatusText, Does.Contain("CRITICAL!"));
        _session.Tick(1f);
        Assert.That(_session.StatusText, Does.Not.Contain("CRITICAL!").And.Contain("키당"));
    }

    [Test]
    public void HandleKey_ShowsGainPopupIncludingBonus()
    {
        List<(string Text, bool IsCritical)> popups = new();
        _session.PopupRequested += (text, isCritical, _) => popups.Add((text, isCritical));
        _session.HandleKey(Key.A);
        Assert.That(popups, Is.EqualTo(new[] { ("+1", false) }));

        // 30타째에는 자동 완성으로 얻은 코드까지 합쳐 보임
        _state.RaiseSkill(SkillType.AutoCompletion);
        for (int i = 0; i < 29; i++)
        {
            _session.HandleKey(Key.A);
        }

        double before = _state.GetAmount(ResourceType.Code);
        _session.HandleKey(Key.A);
        double gained = _state.GetAmount(ResourceType.Code) - before;
        Assert.That(gained, Is.GreaterThan(2d));
        Assert.That(popups[^1].Text, Is.EqualTo($"+{TerminalFormat.Compact(gained)}"));

        // 크리티컬이면 따로 표시
        _state.RaiseSkill(SkillType.Intuition, 5);
        for (int i = 0; i < 100 && !popups[^1].IsCritical; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(popups[^1].IsCritical, Is.True);

        // 10부터는 소수점을 빼고 보임
        GameState state = new(_state.Balance);
        state.RaiseSkill(SkillType.BasicProgramming, 10);
        for (int i = 0; i < 40; i++)
        {
            state.RecordKeystroke();
        }

        _session.InterruptProgram();
        _session.StartProgram(new CodeProgram(state));
        _session.HandleKey(Key.A);
        Assert.That(popups[^1].Text, Does.Match(@"^\+\d{2}$"));
    }

    [Test]
    public void CompleteLine_FinishesCurrentThenNextLine()
    {
        SourceWriter source = new();
        source.Write(1);
        source.CompleteLine();
        Assert.That(source.Lines[^1], Is.EqualTo($"<noparse>{CodeSourceText.Lines[0]}</noparse>_"));

        // 다 쓴 줄에서 다시 완성하면 다음 줄을 끝까지 씀
        int lineCount = source.Lines.Count;
        source.CompleteLine();
        Assert.That(source.Lines.Count, Is.GreaterThan(lineCount));
        string line = source.Lines[^1].Replace("<noparse>", string.Empty).Replace("</noparse>_", string.Empty);
        Assert.That(line, Is.Not.Empty);
        Assert.That(CodeSourceText.Lines, Does.Contain(line));
    }

    [Test]
    public void AutoCompletion_CompletesLineOnThirtiethKey()
    {
        _state.RaiseSkill(SkillType.AutoCompletion);
        SourceWriter expected = new();
        for (int i = 0; i < 30; i++)
        {
            _session.HandleKey(Key.A);
            expected.Write(3);
        }

        expected.CompleteLine();
        Assert.That(string.Join("\n", _session.ScreenLines), Does.Contain(expected.Lines[^1]));
    }

    [Test]
    public void FullFlow_ShowsFlowUntilItDrops()
    {
        for (int i = 0; i < 99; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_session.StatusText, Does.Not.Contain("FLOW"));
        _session.HandleKey(Key.A);
        Assert.That(_session.StatusText, Does.EndWith("  <color=#E3B341>FLOW</color>"));

        // 쉬어서 몰입이 줄면 사라짐
        _state.Tick(4d);
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Does.Not.Contain("FLOW"));
    }

    [Test]
    public void FlowBurst_ShowsRemainingSecondsInYellow()
    {
        _state.RaiseSkill(SkillType.FlowBurst);
        for (int i = 0; i < 200; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_session.StatusText, Does.EndWith("<color=#E3B341>몰입 폭발 2초</color>"));
        _state.Tick(1.5d);
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Does.Contain("몰입 폭발 1초"));

        // 끝나면 다음 프레임에 키당 코드로 돌아옴
        _state.Tick(0.5d);
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Does.Contain("키당 1.5").And.Not.Contain("몰입 폭발"));
    }

    [Test]
    public void NarrowStatus_LeavesRoomForExitGuide()
    {
        // 4분할의 34칸에서 종료 안내 13칸을 빼면 21칸
        _state.Add(ResourceType.Code, 9990d);
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        _state.RaiseSkill(SkillType.FileSystem);
        _state.RaiseSkill(SkillType.Compression);
        _session.Columns = 34;
        _session.Tick(0.3f);
        Assert.That(_session.StatusText, Is.EqualTo("9.99k 키당 840"));

        // 크리티컬은 얻은 코드만, 몰입 폭발은 남은 시간까지 보임
        _state.RaiseSkill(SkillType.Intuition, 5);
        for (int i = 0; i < 100 && !_session.StatusText.Contains("<color"); i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_session.StatusText, Does.Contain("k <color=#E3B341>+").And.Not.Contain("CRITICAL!"));
        _state.RaiseSkill(SkillType.FlowBurst, 5);
        for (int i = 0; i < 250; i++)
        {
            _session.HandleKey(Key.A);
        }

        Assert.That(_session.StatusText, Does.EndWith("k <color=#E3B341>몰입 폭발 10초</color>"));
    }

    [Test]
    public void Restart_KeepsCode()
    {
        _session.HandleKey(Key.A);
        _session.InterruptProgram();
        _session.Submit("./bin/code");
        Assert.That(_session.StatusText, Does.StartWith("코드 1  "));
    }
}
