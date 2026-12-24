using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// 플레이 중인 게임의 해금, 재화, 스킬, 버그, 시간을 바로 바꿔 보는 개발자용 에디터 창(빌드에는 포함되지 않음)
public class DevPanelWindow : EditorWindow
{
    private const float NameWidth = 150f;
    private const float ValueWidth = 170f;
    private const float ButtonWidth = 60f;
    private const float WideButtonWidth = 110f;
    private const double SecondsPerMinute = 60d;
    private const double SecondsPerHour = 3600d;

    private static readonly string[] TabNames = { "해금", "재화", "스킬", "버그" };
    private static readonly float[] TimeScales = { 0f, 1f, 5f, 20f, 100f };
    private static readonly double[] AmountPresets = { 1d, 100d, 10000d, 1000000d };

    // 해금 순서대로 보일 프로그램
    private static readonly string[] Programs =
    {
        ProgramNames.Code,
        ProgramNames.Stats,
        ProgramNames.Build,
        ProgramNames.Release,
        ProgramNames.Upgrade,
        ProgramNames.Debug,
    };

    // 선택한 탭, 스크롤 위치, 재화를 한 번에 바꿀 양
    [SerializeField] private int _tab;
    [SerializeField] private Vector2 _scroll;
    [SerializeField] private double _amount = 100d;

    // 지금 다루는 게임 상태와 그 상태를 바꾸는 클래스(게임을 다시 시작하면 새로 만듦)
    private GameState _state;
    private UnlockRules _rules;
    private DevActions _actions;

    [MenuItem("SudoMakeGame/개발자 패널")]
    private static void Open()
    {
        GetWindow<DevPanelWindow>("개발자 패널");
    }

    private void OnInspectorUpdate()
    {
        // 플레이 중에 바뀌는 수치를 초당 10번 다시 그림
        if (EditorApplication.isPlaying)
        {
            Repaint();
        }
    }

    private void OnGUI()
    {
        // 플레이 중이 아니거나 플레이 중에 다시 컴파일되면 바꿀 상태가 없음
        if (!TryConnect())
        {
            EditorGUILayout.HelpBox(
                EditorApplication.isPlaying
                    ? "플레이 중 다시 컴파일되어 게임 상태가 사라졌습니다. 플레이 모드를 다시 시작하세요."
                    : "플레이 모드에서 사용할 수 있습니다.",
                MessageType.Info);
            return;
        }

        // 시간 조절은 항상 보이고 나머지는 탭으로 나눔
        DrawTime();
        EditorGUILayout.Space();
        _tab = GUILayout.Toolbar(_tab, TabNames);
        using EditorGUILayout.ScrollViewScope scroll = new(_scroll);
        _scroll = scroll.scrollPosition;
        switch (_tab)
        {
            case 0:
                DrawUnlocks();
                break;
            case 1:
                DrawResources();
                break;
            case 2:
                DrawSkills();
                break;
            default:
                DrawBugs();
                break;
        }
    }

    // 실행 중인 게임의 상태를 찾는다(없으면 false)
    private bool TryConnect()
    {
        GameManager manager = EditorApplication.isPlaying ? GameManager.Instance : null;
        GameState state = manager != null ? manager.State : null;
        if (state != _state)
        {
            _state = state;
            _rules = state != null ? new UnlockRules(state) : null;
            _actions = state != null ? new DevActions(state) : null;
        }

        return _state != null;
    }

    // 배속, 시간 건너뛰기, 다시 시작
    private void DrawTime()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"배속 (현재 ×{Time.timeScale:0.##})", GUILayout.Width(NameWidth));
            foreach (float scale in TimeScales)
            {
                string label = scale > 0f ? $"×{scale:0}" : "정지";
                DrawButton(label, () => Time.timeScale = scale, ButtonWidth);
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("시간 건너뛰기", GUILayout.Width(NameWidth));
            DrawButton("1분", () => SkipTime(SecondsPerMinute), ButtonWidth);
            DrawButton("10분", () => SkipTime(10d * SecondsPerMinute), ButtonWidth);
            DrawButton("1시간", () => SkipTime(SecondsPerHour), ButtonWidth);
            DrawButton("8시간", () => SkipTime(8d * SecondsPerHour), ButtonWidth);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("진행 상황", GUILayout.Width(NameWidth));
            DrawButton("처음부터 다시 시작", Restart, WideButtonWidth);
        }
    }

    // 프로그램별 해금 여부와 해금 버튼
    private void DrawUnlocks()
    {
        EditorGUILayout.LabelField(
            $"누적 코드 {Format(_state.TotalCode)} / 빌드 {_state.BuildCount}회 / 배포 {_state.ReleaseCount}회");
        DrawButton("모두 해금", UnlockAll, WideButtonWidth);
        foreach (string program in Programs)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isUnlocked = _rules.IsProgramUnlocked(program);
                EditorGUILayout.LabelField(program, GUILayout.Width(NameWidth));
                DrawButton(
                    isUnlocked ? "해금됨" : "해금", () => _actions.UnlockProgram(program), ButtonWidth, !isUnlocked);
            }
        }
    }

    // 재화별 현재 양과 증감 버튼
    private void DrawResources()
    {
        // 한 번에 바꿀 양
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("바꿀 양", GUILayout.Width(NameWidth));
            _amount = Math.Max(0d, EditorGUILayout.DoubleField(_amount, GUILayout.Width(ValueWidth)));
            foreach (double preset in AmountPresets)
            {
                DrawButton(Format(preset), () => SelectAmount(preset), WideButtonWidth * 0.7f);
            }
        }

        EditorGUILayout.Space();
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            double current = _state.GetAmount(resource.Type);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(resource.DisplayName, GUILayout.Width(NameWidth));
                EditorGUILayout.LabelField(Format(current), GUILayout.Width(ValueWidth));
                DrawButton("-", () => _actions.SetAmount(resource, current - _amount), ButtonWidth);
                DrawButton("+", () => _actions.SetAmount(resource, current + _amount), ButtonWidth);
                DrawButton("비우기", () => _actions.SetAmount(resource, 0d), ButtonWidth);
            }
        }
    }

    // 스킬별 레벨과 올리기 버튼
    private void DrawSkills()
    {
        EditorGUILayout.HelpBox("비용과 해금 조건 없이 올립니다. 낮추려면 처음부터 다시 시작하세요.", MessageType.None);
        DrawButton("모두 최대로", _actions.MaxAllSkills, WideButtonWidth);
        SkillShop shop = new(_state);
        SkillText text = new(_state);
        foreach (SkillBalance skill in _state.Balance.Skills)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool canRaise = !shop.IsMaxLevel(skill);
                EditorGUILayout.LabelField(skill.DisplayName, GUILayout.Width(NameWidth));
                EditorGUILayout.LabelField(
                    $"Lv {_state.GetSkillLevel(skill.Type)} / {skill.MaxLevel}", GUILayout.Width(ButtonWidth * 1.5f));
                DrawButton("+1", () => _actions.AddLevels(skill, 1), ButtonWidth, canRaise);
                DrawButton("최대", () => _actions.AddLevels(skill, skill.MaxLevel), ButtonWidth, canRaise);
                EditorGUILayout.LabelField(text.GetEffect(skill));
            }
        }
    }

    // 버그 만들기 버튼과 남은 버그 목록
    private void DrawBugs()
    {
        IReadOnlyList<Bug> bugs = _state.Bugs.Items;
        EditorGUILayout.LabelField($"버그 {bugs.Count} / {_state.Balance.MaxBugs}");
        using (new EditorGUILayout.HorizontalScope())
        {
            bool canCreate = bugs.Count < _state.Balance.MaxBugs;
            foreach (BugSeverityBalance balance in _state.Balance.BugSeverities)
            {
                BugSeverity severity = balance.Severity;
                string label = $"{BugText.GetSeverityName(severity)} 추가";
                DrawButton(label, () => _actions.CreateBug(severity), WideButtonWidth, canCreate);
            }

            DrawButton("모두 없애기", _actions.ClearBugs, WideButtonWidth, bugs.Count > 0);
        }

        // 보상 없이 상태만 바꾸는 버튼
        foreach (Bug bug in bugs)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawButton("수정", () => _state.Bugs.Remove(bug), ButtonWidth);
                EditorGUILayout.LabelField(
                    $"#{bug.Id} [{BugText.GetSeverityName(bug.Severity)}] {bug.Location} {bug.Description}");
            }
        }
    }

    // 버튼을 그리고 누르면 동작을 실행한다
    private void DrawButton(string label, Action action, float width, bool isEnabled = true)
    {
        using EditorGUI.DisabledScope scope = new(!isEnabled);
        if (GUILayout.Button(label, GUILayout.Width(width)))
        {
            // 목록의 줄 수가 바뀔 수 있으므로 이번 그리기는 멈추고 새로 그림
            action();
            Repaint();
            GUIUtility.ExitGUI();
        }
    }

    // 모든 프로그램의 해금 조건을 채운다
    private void UnlockAll()
    {
        foreach (string program in Programs)
        {
            _actions.UnlockProgram(program);
        }
    }

    // 입력 중인 칸의 글자가 남지 않도록 포커스를 풀고 바꿀 양을 정한다
    private void SelectAmount(double amount)
    {
        GUI.FocusControl(null);
        _amount = amount;
    }

    // 열려 있는 모든 pane의 프로그램까지 시간을 흐르게 한다
    private void SkipTime(double seconds)
    {
        _actions.SkipTime(seconds, FindSessions());
    }

    // 열려 있는 모든 pane의 세션을 모은다
    private static List<TerminalSession> FindSessions()
    {
        List<TerminalSession> sessions = new();
        foreach (TerminalPane pane in FindObjectsByType<TerminalPane>(FindObjectsSortMode.None))
        {
            sessions.Add(pane.Session);
        }

        return sessions;
    }

    // 씬을 다시 불러와 게임 상태와 터미널을 처음으로 되돌린다
    private static void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private static string Format(double value)
    {
        return value.ToString("#,0.##", CultureInfo.InvariantCulture);
    }
}
