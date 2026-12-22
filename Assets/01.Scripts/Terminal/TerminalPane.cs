using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 터미널 세션 하나를 화면에 그리는 pane
public class TerminalPane : MonoBehaviour
{
    private const string PromptUser = "<color=#3FB950>user@sudo</color>";
    private const string PromptPathColor = "#58A6FF";

    [SerializeField] private TMP_Text _outputText;
    [SerializeField] private TMP_Text _promptText;
    [SerializeField] private ScrollRect _outputScroll;

    // 출력 문자열을 조립할 때 재사용하는 버퍼
    private readonly StringBuilder _outputBuilder = new();

    // 이 pane이 그리는 세션
    public TerminalSession Session { get; private set; }

    private void OnDestroy()
    {
        // 세션 이벤트 구독 해제
        Unbind();
    }

    // 그릴 세션을 연결하고 화면을 갱신한다
    public void Bind(TerminalSession session)
    {
        // 이전 세션 연결 해제
        Unbind();

        // 새 세션 연결
        Session = session;
        Session.OutputChanged += RenderOutput;

        // 현재 상태로 화면 갱신
        RenderOutput();
        RenderPrompt();
    }

    // 연결된 세션의 이벤트 구독을 해제한다
    private void Unbind()
    {
        if (Session == null)
        {
            return;
        }

        Session.OutputChanged -= RenderOutput;
        Session = null;
    }

    // 세션의 출력 줄을 Output 텍스트에 그린다
    private void RenderOutput()
    {
        // 줄을 하나의 문자열로 합침
        _outputBuilder.Clear();
        foreach (string line in Session.OutputLines)
        {
            _outputBuilder.Append(line).Append('\n');
        }

        // 텍스트 반영
        _outputText.SetText(_outputBuilder);

        // 맨 아래로 스크롤
        ScrollToBottom();
    }

    // 현재 경로를 반영해 프롬프트를 그린다
    private void RenderPrompt()
    {
        _promptText.SetText($"{PromptUser}:<color={PromptPathColor}>{Session.CurrentPath}</color>$");
    }

    // 출력 스크롤을 맨 아래로 내린다
    private void ScrollToBottom()
    {
        // 레이아웃을 먼저 갱신해야 새 줄까지 내려감
        Canvas.ForceUpdateCanvases();
        _outputScroll.verticalNormalizedPosition = 0f;
    }
}
