using NUnit.Framework;
using UnityEditor;

// 방향키를 누르고 있을 때 목록만 계속 이동하는지 확인하는 테스트
public class KeyRepeaterTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    [Test]
    public void Tick_WaitsThenRepeats()
    {
        // 누른 프레임과 0.4초가 되기 전에는 반복하지 않음
        KeyRepeater repeater = new();
        Assert.That(repeater.Tick(1, 0.1f), Is.False);
        Assert.That(repeater.Tick(1, 0.3f), Is.False);
        Assert.That(repeater.Tick(1, 0.11f), Is.True);

        // 그 뒤로는 0.05초마다 반복
        Assert.That(repeater.Tick(1, 0.03f), Is.False);
        Assert.That(repeater.Tick(1, 0.03f), Is.True);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Tick_ReleaseOrOppositeKey_WaitsAgain(int next)
    {
        KeyRepeater repeater = new();
        repeater.Tick(1, 0f);
        Assert.That(repeater.Tick(1, 0.5f), Is.True);
        Assert.That(repeater.Tick(next, 0.5f), Is.False);
        Assert.That(repeater.Tick(1, 0.5f), Is.False);
        Assert.That(repeater.Tick(1, 0.3f), Is.False);
    }

    [Test]
    public void RepeatSelection_MovesListButDoesNotWriteCode()
    {
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        state.RecordRelease();
        TerminalSession session = new(new CommandShell(state), new VirtualFileSystem());

        // 셸에서는 아무 일도 없음
        session.RepeatSelection(1);

        foreach (IProgram program in new IProgram[] { new LearnProgram(state), new UpgradeProgram(state) })
        {
            session.StartProgram(program);
            string before = string.Join("\n", session.ScreenLines);
            session.RepeatSelection(1);
            Assert.That(string.Join("\n", session.ScreenLines), Is.Not.EqualTo(before));
        }

        // code에서는 누르고 있어도 코드가 쌓이지 않음
        session.StartProgram(new CodeProgram(state));
        session.RepeatSelection(1);
        Assert.That(state.GetAmount(ResourceType.Code), Is.EqualTo(0d));
    }
}
