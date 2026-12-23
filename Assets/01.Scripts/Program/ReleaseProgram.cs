using System.Collections.Generic;
using System.Globalization;
using UnityEngine.InputSystem;

// 가진 패키지를 모두 배포하고 결과 표를 셸에 남긴 뒤 바로 끝나는 프로그램
public class ReleaseProgram : IProgram
{
    // 표에서 값이 시작하는 칸
    private const int ValueColumn = 12;

    private const string SuccessColor = "#3FB950";

    private readonly GameState _state;

    public ReleaseProgram(GameState state)
    {
        _state = state;
    }

    public void Start(TerminalSession session)
    {
        // 배포한 결과나 안내를 남기고 셸로 돌아감
        if (ReleaseResult.TryRelease(_state, out ReleaseResult result))
        {
            session.AppendOutputLines(CreateTable(result));
        }
        else
        {
            session.AppendOutput("배포할 패키지가 없습니다. 먼저 ./build로 빌드하세요.");
        }

        session.ExitProgram();
    }

    public void HandleKey(Key key)
    {
        // 시작하자마자 끝나므로 받을 키가 없음
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 시작하자마자 끝나므로 진행할 것이 없음
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 배포 결과를 표의 줄로 만든다
    private List<string> CreateTable(ReleaseResult result)
    {
        List<string> lines = new()
        {
            $"<color={SuccessColor}>배포 완료</color>",
            FormatRow("판매량", $"{TerminalFormat.Number(result.Packages)}개"),
        };

        // 위시리스트는 해금된 뒤에만 보임
        if (_state.HasKnowledge(KnowledgeType.StoreListing))
        {
            lines.Add(FormatRow("위시리스트", $"{TerminalFormat.Number(result.Wishlists)}개 사용"));
        }

        lines.Add(FormatRow("수익", $"+{TerminalFormat.Number(result.Revenue)}"));
        string fans = $"+{TerminalFormat.Number(result.Fans)}";
        if (result.WontfixMultiplier < 1d)
        {
            fans += $" (버그 많음 {BugText.FormatFanLoss(result.WontfixMultiplier)})";
        }

        lines.Add(FormatRow("획득 팬", fans));
        lines.Add(FormatRow("평판", FormatReputation(result)));
        return lines;
    }

    // 평판을 배포 전 -> 후 (변화량)으로 표시한다
    private static string FormatReputation(ReleaseResult result)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:0.##} -> {1:0.##} ({2:+0.##;-0.##;0})",
            result.PreviousReputation,
            result.CurrentReputation,
            result.CurrentReputation - result.PreviousReputation);
    }

    private static string FormatRow(string name, string value)
    {
        return $"{name}{TerminalColumns.At(ValueColumn)}{value}";
    }
}
