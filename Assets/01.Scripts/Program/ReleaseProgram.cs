using System.Collections.Generic;
using System.Globalization;
using UnityEngine.InputSystem;

// 지금 배포하면 받을 값을 실시간으로 보여 주고, Enter를 누를 때마다 가진 패키지를 모두 배포하는 프로그램
public class ReleaseProgram : IProgram
{
    // 표에서 값이 시작하는 칸
    private const int ValueColumn = 12;

    // 미리보기를 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    private const string StatusText = "release  Enter 배포";
    private const string TitleColor = "#79C0FF";
    private const string SuccessColor = "#3FB950";
    private const string DimColor = "#6E7681";

    private readonly GameState _state;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    // 다음 배포 전까지 아래에 남기는 마지막 결과나 안내
    private readonly List<string> _lastResult = new();

    private TerminalSession _session;

    // 마지막으로 그린 뒤 흐른 시간
    private float _elapsedSeconds;

    public ReleaseProgram(GameState state)
    {
        _state = state;
    }

    public void Start(TerminalSession session)
    {
        // 미리보기와 상태 줄 표시
        _session = session;
        _session.SetStatus(StatusText);
        Render();
    }

    public void HandleKey(Key key)
    {
        // Enter만 배포로 받음
        if (key is Key.Enter or Key.NumpadEnter)
        {
            Release();
        }
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 다른 pane의 빌드나 시간이 바꾼 값을 정해진 간격마다 반영
        _elapsedSeconds += deltaTime;
        if (_elapsedSeconds >= RefreshSeconds)
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 가진 패키지를 모두 배포하고 결과 표를 아래에 남긴다
    private void Release()
    {
        _lastResult.Clear();
        if (ReleaseResult.TryRelease(_state, out ReleaseResult result))
        {
            AddResultTable(result);
        }
        else
        {
            _lastResult.Add("배포할 패키지가 없습니다. 먼저 ./build로 빌드하세요.");
        }

        Render();
    }

    // 미리보기 아래에 마지막 결과를 붙여 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _lines.Clear();
        AddPreview(ReleaseResult.Preview(_state));
        if (_lastResult.Count > 0)
        {
            _lines.Add(string.Empty);
            _lines.AddRange(_lastResult);
        }

        _session.SetScreen(_lines);
    }

    // 지금 배포하면 받을 값을 넣는다
    private void AddPreview(ReleaseResult preview)
    {
        _lines.Add($"<color={TitleColor}>지금 배포하면</color>");
        _lines.Add(FormatRow("패키지", $"{TerminalFormat.Number(preview.Packages)}개"));
        if (_state.HasKnowledge(KnowledgeType.StoreListing))
        {
            _lines.Add(FormatRow("위시리스트", $"{TerminalFormat.Number(preview.Wishlists)}개 사용"));
        }

        _lines.Add(FormatRow("예상 수익", $"+{TerminalFormat.Number(preview.Revenue)}"));
        _lines.Add(FormatRow("예상 팬", FormatFans(preview)));
        _lines.Add(string.Empty);
        _lines.Add($"<color={DimColor}>Enter를 누르면 가진 패키지를 모두 배포합니다.</color>");
    }

    // 배포 결과를 표의 줄로 넣는다
    private void AddResultTable(ReleaseResult result)
    {
        _lastResult.Add($"<color={SuccessColor}>배포 완료</color>");
        _lastResult.Add(FormatRow("판매량", $"{TerminalFormat.Number(result.Packages)}개"));

        // 위시리스트는 해금된 뒤에만 보임
        if (_state.HasKnowledge(KnowledgeType.StoreListing))
        {
            _lastResult.Add(FormatRow("위시리스트", $"{TerminalFormat.Number(result.Wishlists)}개 사용"));
        }

        _lastResult.Add(FormatRow("수익", $"+{TerminalFormat.Number(result.Revenue)}"));
        _lastResult.Add(FormatRow("획득 팬", FormatFans(result)));
        _lastResult.Add(FormatRow("평판", FormatReputation(result)));
    }

    // 얻는 팬을 표시한다(wontfix로 줄었으면 줄어든 비율도 함께)
    private static string FormatFans(ReleaseResult result)
    {
        string fans = $"+{TerminalFormat.Number(result.Fans)}";
        if (result.WontfixMultiplier < 1d)
        {
            fans += $" (버그 많음 {BugText.FormatFanLoss(result.WontfixMultiplier)})";
        }

        return fans;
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
