using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

// pane이 세션의 출력만 화면에 그리는지 확인하는 테스트
public class TerminalPaneTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const string PanePath = "Assets/02.Prefabs/TerminalPane.prefab";

    private GameObject _canvas;
    private TerminalPane _pane;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 캔버스 아래에 pane 하나를 만들고 새 세션을 연결
        _canvas = new GameObject("TestCanvas", typeof(Canvas));
        _pane = Object.Instantiate(AssetDatabase.LoadAssetAtPath<TerminalPane>(PanePath), _canvas.transform);
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _session = new TerminalSession(new CommandShell(state), new VirtualFileSystem());
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_canvas);
    }

    [Test]
    public void Bind_EmptySession_DrawsNothingInOutput()
    {
        // 화면 분할로 생긴 새 pane처럼 출력이 없는 세션
        _pane.Bind(_session);
        Assert.That(GetDrawnOutput().Trim('\n', '\u200B'), Is.Empty);
        Assert.That(_session.Rows, Is.GreaterThan(0));
    }

    [Test]
    public void Bind_KeepsExistingOutput()
    {
        _session.AppendOutput("hello");
        _pane.Bind(_session);
        Assert.That(GetDrawnOutput(), Does.Contain("hello"));
    }

    // 출력 텍스트가 실제로 그리는 글자를 돌려준다
    private string GetDrawnOutput()
    {
        SerializedObject pane = new(_pane);
        TMP_Text output = (TMP_Text)pane.FindProperty("_outputText").objectReferenceValue;
        output.ForceMeshUpdate(true);
        return output.GetParsedText();
    }
}
