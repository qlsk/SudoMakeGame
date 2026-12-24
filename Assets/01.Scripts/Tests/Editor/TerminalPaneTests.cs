using DG.Tweening;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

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
        // 편집 모드에서는 OnDisable이 불리지 않으므로 떠오르던 글자의 트윈도 직접 멈춤
        DOTween.KillAll();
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

    [TestCase(null, 480f, "user@sudo:~$")]
    [TestCase("dev_01", 480f, "dev_01@sudo:~$")]
    [TestCase("abcdefghijklmnopqrst", 960f, "abcdefghijklmnopqrst@sudo:~$")]
    [TestCase("abcdefghijklmnopqrst", 480f, "abcdefghij..@sudo:~$")]
    public void Prompt_ShowsLoginIdOrUser(string loginId, float width, string expected)
    {
        // 4분할(480, 34열)에서는 입력할 자리가 남도록 긴 아이디를 줄임
        _pane.RectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        CommandShell shell = new(state, getLoginId: () => loginId);
        _pane.Bind(new TerminalSession(shell, new VirtualFileSystem()));
        TMP_Text prompt = (TMP_Text)new SerializedObject(_pane).FindProperty("_promptText").objectReferenceValue;
        prompt.ForceMeshUpdate(true);
        Assert.That(prompt.GetParsedText(), Is.EqualTo(expected));
    }

    [Test]
    public void ScrollLines_MovesByLinesAndFollowsOutputAgainAtBottom()
    {
        // 화면보다 긴 출력을 맨 아래까지 내린 상태에서 시작
        _pane.RectTransform.sizeDelta = new Vector2(800f, 400f);
        for (int i = 0; i < 100; i++)
        {
            _session.AppendOutput($"line {i}");
        }

        _pane.Bind(_session);
        float bottom = GetScrollY();
        Assert.That(bottom, Is.GreaterThan(1000f));

        // 글자 크기 22의 한 줄은 약 25.57
        _pane.ScrollLines(-3f);
        float scrolled = GetScrollY();
        Assert.That(bottom - scrolled, Is.EqualTo(76.7f).Within(0.1f));

        // 위로 올려 둔 동안에는 새 출력이 나와도 그대로
        _session.AppendOutput("new");
        Assert.That(GetScrollY(), Is.EqualTo(scrolled).Within(0.1f));

        // 끝을 넘지 않고, 맨 아래로 돌아오면 새 출력을 따라감
        _pane.ScrollLines(1000f);
        float newBottom = GetScrollY();
        Assert.That(newBottom, Is.GreaterThan(bottom));
        _session.AppendOutput("new");
        Assert.That(GetScrollY(), Is.GreaterThan(newBottom));
        _pane.ScrollLines(-1000f);
        Assert.That(GetScrollY(), Is.EqualTo(0f));
    }

    [Test]
    public void Popup_StartsAtCursorAndStaysInsidePane()
    {
        _pane.RectTransform.sizeDelta = new Vector2(800f, 400f);
        _pane.Bind(_session);
        _session.StartProgram(new CodeProgram(new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath))));
        _session.SetScreen(new[] { "first", "abc_" });
        _session.ShowPopup("+1", false);
        GainPopup popup = _pane.GetComponentInChildren<GainPopup>();
        TMP_Text output = (TMP_Text)new SerializedObject(_pane).FindProperty("_outputText").objectReferenceValue;
        TMP_CharacterInfo cursor = output.textInfo.characterInfo[9];
        Vector3 position = output.transform.InverseTransformPoint(popup.transform.position);
        Assert.That(cursor.character, Is.EqualTo('_'));
        Assert.That(position.x, Is.EqualTo(cursor.origin).Within(0.1f));
        Assert.That(position.y, Is.InRange(cursor.descender, cursor.ascender));

        // 오른쪽 끝에서는 pane 안으로 당김
        popup.Hide();
        _session.SetScreen(new[] { new string('a', _session.Columns - 1) });
        _session.ShowPopup("+123k", false);
        popup = _pane.GetComponentInChildren<GainPopup>();
        float right = popup.transform.localPosition.x + popup.GetComponent<TMP_Text>().preferredWidth;
        Assert.That(right, Is.LessThanOrEqualTo(((RectTransform)popup.transform.parent).rect.xMax + 0.1f));

        // 프로그램을 나가면 남은 글자도 사라짐
        _session.InterruptProgram();
        Assert.That(_pane.GetComponentInChildren<GainPopup>(), Is.Null);
    }

    [Test]
    public void Shake_ReturnsToOriginalPlace()
    {
        _pane.Bind(_session);
        ScrollRect scroll = (ScrollRect)new SerializedObject(_pane).FindProperty("_outputScroll").objectReferenceValue;
        Vector2 min = scroll.viewport.offsetMin;
        Vector2 max = scroll.viewport.offsetMax;

        // 흔들리는 중에 새로 흔들거나 공지로 여백이 바뀌어도 자리가 밀리지 않음
        _session.Shake(8f, 0.3f);
        DOTween.ManualUpdate(0.05f, 0.05f);
        _session.Shake(8f, 0.3f);
        DOTween.ManualUpdate(0.05f, 0.05f);
        _session.StartProgram(new CodeProgram(new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath))));
        _session.InterruptProgram();
        Assert.That(Vector2.Distance(scroll.viewport.offsetMin, min), Is.LessThan(0.01f));
        Assert.That(Vector2.Distance(scroll.viewport.offsetMax, max), Is.LessThan(0.01f));
    }

    private float GetScrollY()
    {
        ScrollRect scroll = (ScrollRect)new SerializedObject(_pane).FindProperty("_outputScroll").objectReferenceValue;
        return scroll.content.anchoredPosition.y;
    }

    // 출력 텍스트가 실제로 그리는 글자를 돌려준다
    private string GetDrawnOutput()
    {
        SerializedObject pane = new(_pane);
        TMP_Text output = (TMP_Text)pane.FindProperty("_outputText").objectReferenceValue;
        output.ForceMeshUpdate(true);
        return output.GetParsedText();
    }

    [Test]
    public void HazeStage_ThickensAndClears()
    {
        Graphic haze = _pane.transform.Find("Haze").GetComponent<Graphic>();
        Assert.IsFalse(haze.enabled);

        // 단계가 오를수록 짙어짐
        _pane.SetHazeStage(1);
        DOTween.CompleteAll();
        float firstAlpha = haze.color.a;
        Assert.IsTrue(haze.enabled);
        Assert.Greater(firstAlpha, 0f);

        _pane.SetHazeStage(4);
        DOTween.CompleteAll();
        Assert.AreEqual(firstAlpha * 4f, haze.color.a, 0.001f);

        // 몰입이 풀리면 걷히고 더 그리지 않음
        _pane.SetHazeStage(0);
        DOTween.CompleteAll();
        Assert.AreEqual(0f, haze.color.a, 0.001f);
        Assert.IsFalse(haze.enabled);
    }
}
