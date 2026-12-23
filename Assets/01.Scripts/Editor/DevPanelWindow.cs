using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// 플레이 중인 게임의 해금, 재화, 지식, 업그레이드, 버그, AI, 포맷, 시간을 바로 바꿔 보는 개발자용 에디터 창(빌드에는 포함되지 않음)
public class DevPanelWindow : EditorWindow
{
    private const float NameWidth = 150f;
    private const float ValueWidth = 170f;
    private const float ButtonWidth = 60f;
    private const float WideButtonWidth = 110f;
    private const double SecondsPerMinute = 60d;
    private const double SecondsPerHour = 3600d;

    private static readonly string[] TabNames = { "해금", "재화", "지식", "업그레이드", "버그", "AI", "포맷" };
    private static readonly float[] TimeScales = { 0f, 1f, 5f, 20f, 100f };
    private static readonly double[] AmountPresets = { 1d, 100d, 10000d, 1000000d };

    // 해금 순서대로 보일 프로그램
    private static readonly string[] Programs =
    {
        ProgramNames.Code,
        ProgramNames.Stats,
        ProgramNames.Build,
        ProgramNames.Release,
        ProgramNames.Learn,
        ProgramNames.Upgrade,
        ProgramNames.Debug,
        ProgramNames.Ai,
        ProgramNames.Format,
    };

    private static readonly AgentTask[] AgentTasks = (AgentTask[])Enum.GetValues(typeof(AgentTask));

    // 선택한 탭, 스크롤 위치, 재화를 한 번에 바꿀 양
    [SerializeField] private int _tab;
    [SerializeField] private Vector2 _scroll;
    [SerializeField] private double _amount = 100d;

    // 지금 다루는 게임 상태와 그 상태를 바꾸는 클래스(게임을 다시 시작하면 새로 만듦)
    private GameState _state;
    private UnlockRules _rules;
    private FormatRules _formatRules;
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
                DrawKnowledge();
                break;
            case 3:
                DrawUpgrades();
                break;
            case 4:
                DrawBugs();
                break;
            case 5:
                DrawAgents();
                break;
            default:
                DrawFormat();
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
            _formatRules = state != null ? new FormatRules(state) : null;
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

    // 재화별 현재 양과 한계치, 증감 버튼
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
            double limit = _state.GetLimit(resource.Type);
            using (new EditorGUILayout.HorizontalScope())
            {
                string limitText = resource.HasLimit ? $" / {Format(limit)}" : string.Empty;
                EditorGUILayout.LabelField(resource.DisplayName, GUILayout.Width(NameWidth));
                EditorGUILayout.LabelField(Format(current) + limitText, GUILayout.Width(ValueWidth));
                DrawButton("-", () => _actions.SetAmount(resource, current - _amount), ButtonWidth);
                DrawButton("+", () => _actions.SetAmount(resource, current + _amount), ButtonWidth);
                DrawButton("비우기", () => _actions.SetAmount(resource, 0d), ButtonWidth);
                DrawButton("최대", () => _actions.SetAmount(resource, limit), ButtonWidth, resource.HasLimit);
            }
        }
    }

    // 지식별 습득 여부와 배우기 버튼
    private void DrawKnowledge()
    {
        EditorGUILayout.HelpBox("비용 없이 배우고, 선행 지식도 함께 배웁니다.", MessageType.None);
        DrawButton("모두 배우기", LearnAll, WideButtonWidth);
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isLearned = _state.HasKnowledge(knowledge.Type);
                EditorGUILayout.LabelField(knowledge.DisplayName, GUILayout.Width(NameWidth));
                DrawButton(
                    isLearned ? "배움" : "배우기", () => _actions.Learn(knowledge.Type), ButtonWidth, !isLearned);
                EditorGUILayout.LabelField(KnowledgeText.GetEffect(knowledge, _state.Balance));
            }
        }
    }

    // 업그레이드별 레벨과 올리기 버튼
    private void DrawUpgrades()
    {
        EditorGUILayout.HelpBox("비용과 해금 조건 없이 올립니다. 낮추려면 처음부터 다시 시작하세요.", MessageType.None);
        UpgradeShop shop = new(_state);
        UpgradeText text = new(_state);
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string maxText = upgrade.MaxLevel > 0 ? $" / {upgrade.MaxLevel}" : string.Empty;
                bool canRaise = !shop.IsMaxLevel(upgrade);
                EditorGUILayout.LabelField(upgrade.DisplayName, GUILayout.Width(NameWidth));
                EditorGUILayout.LabelField(
                    $"Lv {_state.GetUpgradeLevel(upgrade.Type)}{maxText}", GUILayout.Width(ButtonWidth * 1.5f));
                DrawButton("+1", () => _actions.AddLevels(upgrade, 1), ButtonWidth, canRaise);
                DrawButton("+10", () => _actions.AddLevels(upgrade, 10), ButtonWidth, canRaise);
                EditorGUILayout.LabelField($"{text.GetGain(upgrade)}  {text.GetPenalty(upgrade)}");
            }
        }
    }

    // 버그 만들기 버튼과 남은 버그 목록
    private void DrawBugs()
    {
        IReadOnlyList<Bug> bugs = _state.Bugs.Items;
        string wontfix = BugText.FormatFanLoss(_state.WontfixFanMultiplier);
        EditorGUILayout.LabelField($"버그 {bugs.Count} / {_state.Balance.MaxBugs}, 다음 배포 팬 {wontfix}");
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
                DrawButton("수정", () => _state.Bugs.Remove(bug, BugState.Fixed), ButtonWidth);
                DrawButton("wontfix", () => _state.Bugs.Remove(bug, BugState.Wontfix), ButtonWidth);
                EditorGUILayout.LabelField(
                    $"#{bug.Id} [{BugText.GetSeverityName(bug.Severity)}] {bug.Location} {bug.Description}");
            }
        }
    }

    // Agent 수와 속도, 업무별 배치와 지금 하는 일
    private void DrawAgents()
    {
        AgentTeam agents = _state.Agents;
        int paneCount = FindSessions().Count;
        bool hasPaneRoom = paneCount < _state.PaneCapacity;
        EditorGUILayout.HelpBox(
            "Agent는 비용 없이 늘어나고 최대 pane 수까지 둘 수 있습니다. 업무를 처음 배치하려면 빈 pane 자리가 필요합니다.",
            MessageType.None);
        using (new EditorGUILayout.HorizontalScope())
        {
            bool canAdd = agents.Count < agents.MaxCount;
            EditorGUILayout.LabelField(
                $"Agent {agents.Count} / {agents.MaxCount}명 (대기 {agents.IdleCount})", GUILayout.Width(ValueWidth));
            DrawButton("+1", () => _actions.AddAgent(), ButtonWidth, canAdd);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"pane {paneCount} / {_state.PaneCapacity}개", GUILayout.Width(ValueWidth));
            DrawButton(
                "한도 최대로", _actions.RaisePaneCapacity, WideButtonWidth, _state.PaneCapacity < _state.Balance.MaxPanes);
        }

        // 배치한 만큼 드는 비용과 결과에 영향을 주는 수치
        string shortage = agents.IsShortOfUpkeep ? " (돈이 부족해 멈춤)" : string.Empty;
        EditorGUILayout.LabelField($"유지비 초당 {Format(agents.UpkeepPerSecond)}{shortage}");
        EditorGUILayout.LabelField(
            $"속도 ×{Format(agents.SpeedMultiplier)}, 할루시네이션 {Format(_state.HallucinationChance * 100d)}%");

        EditorGUILayout.Space();
        foreach (AgentTask task in AgentTasks)
        {
            int count = agents.GetAssigned(task);
            bool canAssign = agents.IdleCount > 0 && (count > 0 || hasPaneRoom);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{AgentText.GetName(task)} {count}명", GUILayout.Width(NameWidth));
                DrawButton("-", () => agents.TryAssign(task, count - 1), ButtonWidth, count > 0);
                DrawButton("+", () => agents.TryAssign(task, count + 1), ButtonWidth, canAssign);
                EditorGUILayout.LabelField(count > 0 ? AgentText.GetActivity(_state, task) : string.Empty);
            }
        }
    }

    // 포맷 조건과 실행 버튼, 포맷 업그레이드
    private void DrawFormat()
    {
        EditorGUILayout.HelpBox(
            "포맷하면 지식, 권한 조각, 포맷 업그레이드만 남고 활성 pane을 뺀 나머지 pane이 닫힙니다.", MessageType.None);
        EditorGUILayout.LabelField($"포맷 {_state.FormatCount}회, 권한 조각 +{_formatRules.GetFragments()} 예정");
        using (new EditorGUILayout.HorizontalScope())
        {
            string fans = $"팬 {Format(_state.GetAmount(ResourceType.Fans))} / {Format(_formatRules.RequiredFans)}";
            EditorGUILayout.LabelField(fans, GUILayout.Width(ValueWidth));
            DrawButton("조건 채우기", _actions.FillFormatFans, WideButtonWidth, !_formatRules.CanFormat);
            DrawButton("포맷", () => _actions.TryFormat(FindSessions()), ButtonWidth, _formatRules.CanFormat);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("포맷 업그레이드 (비용과 순서 없이 얻기)", EditorStyles.boldLabel);
        foreach (FormatUpgradeBalance upgrade in _state.Balance.FormatUpgrades)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isOwned = _state.HasFormatUpgrade(upgrade.Type);
                EditorGUILayout.LabelField(FormatScreen.GetName(upgrade.Type), GUILayout.Width(NameWidth));
                DrawButton(
                    isOwned ? "보유" : "얻기", () => _state.AddFormatUpgrade(upgrade.Type), ButtonWidth, !isOwned);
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

    private void LearnAll()
    {
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            _actions.Learn(knowledge.Type);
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
