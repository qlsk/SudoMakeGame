using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// 부팅 화면에서 고른 곳에 진행을 자동으로 저장하고, 저장하지 못하면 이유를 알리는 클래스
[DefaultExecutionOrder(-90)]
public class SaveManager : SingletonBehaviour<SaveManager>, IOptionHost
{
    // 끄기 전에 마지막 저장을 기다리는 최대 시간(초)
    private const float MaxQuitSeconds = 5f;

    // 저장하지 못했거나 다시 저장됐을 때 공지할 문구를 알림
    public event Action<string> SaveStatusChanged;

    // 로컬에서 계정으로 옮겨 프롬프트에 보일 이름이 바뀌었을 때 알림
    public event Action LoginIdChanged;

    // 접속할 Supabase 프로젝트
    [SerializeField] private SupabaseSettings _settings;

    private Account _account;
    private LocalSaveStore _localStore;
    private CloudSaveStore _cloudStore;

    // 자동 저장과 저장할 곳(게임을 시작하기 전에는 null)
    private AutoSaver _saver;
    private ISaveStore _store;

    // 저장할 때 지금 화면 배치를 담아 주는 함수(TerminalManager가 넣음)
    private Func<PaneSaveData> _captureLayout;

    // 초기화를 골랐으면 지금 진행 대신 저장할 새 진행(고르지 않았으면 null)
    private SaveData _resetData;

    // 마지막으로 알린 저장 상태(알린 적이 없으면 null)
    private string _saveStatus;

    // 끄기 전의 마지막 저장(끄는 중이 아니면 null)과 기다린 시간, 꺼도 되는지 여부
    private Task _finishing;
    private float _quitSeconds;
    private bool _canQuit;

    // 게임을 시작하면서 셸에 보일 안내(없으면 빈 문자열)
    public string StartNotice { get; private set; } = string.Empty;

    // 불러온 진행에 저장된 화면 배치(없으면 null)
    public PaneSaveData StartLayout { get; private set; }

    // 로그인해서 하는 중이면 그 아이디(로컬이면 null, 도중에 로그인이 만료되어도 그대로)
    public string LoginId { get; private set; }

    // 계정 없이 PC에 저장하며 하는 중인지 여부
    public bool IsLocal => _store == null || _store == _localStore;

    // 다른 곳에서 로그인해 저장이 멈췄으면 새 진행으로 바꿀 수 없음
    public bool CanReset => _saver is { IsStopped: false };

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this)
        {
            return;
        }

        // 저장 파일과 로그인 정보는 플레이어별 폴더에 둠
        SaveFolder folder = new(GetSavePath());
        SupabaseClient client = new(_settings, new UnityHttpSender());
        _account = new Account(client, folder);
        _localStore = new LocalSaveStore(folder);
        _cloudStore = new CloudSaveStore(client, _account, folder);
    }

    // 저장 폴더의 경로를 정한다
    private static string GetSavePath()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // 웹의 기본 폴더는 게임을 새로 올려 주소가 바뀌면 달라지므로 이름을 고정함
        return "/idbfs/qlsk-sudomakegame";
#else
        return Application.persistentDataPath;
#endif
    }

    private void OnEnable()
    {
        Application.wantsToQuit += OnWantsToQuit;
    }

    private void OnDisable()
    {
        Application.wantsToQuit -= OnWantsToQuit;
    }

    private void Update()
    {
        // 마지막 저장이 끝났거나 오래 걸리면 끔(못 올린 진행은 PC에 남아 있음)
        if (_finishing != null)
        {
            _quitSeconds += Time.unscaledDeltaTime;
            if (_finishing.IsCompleted || _quitSeconds >= MaxQuitSeconds)
            {
                _canQuit = true;
                ExitGame();
            }

            return;
        }

        _saver?.Tick(Time.unscaledDeltaTime);
    }

    private void OnApplicationQuit()
    {
        // 기다리지 못하고 꺼질 때(에디터에서 플레이를 멈출 때 등)는 PC에만 남김
        if (!_canQuit)
        {
            _saver?.SaveToDisk();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_saver != null)
        {
            _saver.ErrorChanged -= NotifySaveStatus;
        }
    }

    // 게임을 시작할 곳을 고르는 부팅 화면을 만든다
    public BootProgram CreateBootProgram()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // 웹에서는 게임을 끌 수 없으므로 종료 메뉴를 넣지 않음
        return new BootProgram(_account, _localStore, _cloudStore, BeginGame);
#else
        return new BootProgram(_account, _localStore, _cloudStore, BeginGame, Quit);
#endif
    }

    // 불러온 진행으로 게임을 시작하고 같은 곳에 자동으로 저장한다
    private void BeginGame(ISaveStore store, SaveData data, string notice)
    {
        GameManager.Instance.StartGame(data);
        StartNotice = notice;
        StartLayout = data?.Layout;
        StartSaving(store);
    }

    // 이제부터 store에 자동으로 저장한다(저장하던 곳이 있으면 그곳에는 더 저장하지 않음)
    private void StartSaving(ISaveStore store)
    {
        if (_saver != null)
        {
            _saver.ErrorChanged -= NotifySaveStatus;
            GameManager.Instance.State.CheckpointReached -= _saver.Request;
        }

        _store = store;
        LoginId = IsLocal ? null : _account.Id;
        _saveStatus = null;
        _saver = new AutoSaver(store, Capture);
        _saver.ErrorChanged += NotifySaveStatus;
        GameManager.Instance.State.CheckpointReached += _saver.Request;
    }

    // 로컬 진행을 옮길 계정으로 로그인하고, 그 계정에 이미 진행이 있는지 돌려준다
    public async Task<bool> SignInForSyncAsync(string id, string password)
    {
        await _account.SignInAsync(id, password);
        return await _cloudStore.HasProgressAsync();
    }

    // 로컬 진행을 로그인한 계정에 덮어쓰고 이제부터 그 계정에 저장한다
    public async Task SyncAsync()
    {
        await _cloudStore.ReplaceAsync(Capture());

        // 기다리는 동안 시작 메뉴로 돌아갔으면 저장할 게임이 없음
        if (this == null)
        {
            return;
        }

        // 로컬에는 옮긴 때까지의 진행을 남김
        _saver.SaveToDisk();
        StartSaving(_cloudStore);
        LoginIdChanged?.Invoke();
    }

    // 저장한 뒤 부팅 화면의 시작 메뉴로 돌아간다(계정이면 이 PC의 로그인 정보도 지움)
    public void Logout()
    {
        _ = ReturnToMenuAsync(!IsLocal);
    }

    // 저장된 진행을 새 게임으로 바꾸고 시작 메뉴로 돌아간다(로그인은 유지)
    public void ResetProgress()
    {
        // 이 뒤의 모든 저장은 새 진행을 남기므로 도중에 꺼져도 지금 진행으로 돌아가지 않음
        _resetData = GameManager.CreateNewSave(GameManager.Instance.Balance);
        _ = ReturnToMenuAsync(false);
    }

    // 저장할 진행을 돌려준다(초기화를 골랐으면 새 진행)
    private SaveData Capture()
    {
        if (_resetData != null)
        {
            return _resetData;
        }

        SaveData data = GameManager.Instance.Capture();
        data.Layout = _captureLayout?.Invoke();
        return data;
    }

    // 저장할 때 화면 배치를 담아 줄 함수를 받는다
    public void SetLayoutSource(Func<PaneSaveData> captureLayout)
    {
        _captureLayout = captureLayout;
    }

    // 저장한 뒤 게임을 끈다(에디터는 wantsToQuit을 부르지 않으므로 저장을 직접 시작)
    public void Quit()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // 웹에서는 끄면 화면이 멈춘 채 남으므로 저장하고 시작 메뉴로 돌아감
        _ = ReturnToMenuAsync(false);
        return;
#else
        // 저장이 바로 끝나지 않으면 Update가 기다렸다가 끔
        if (OnWantsToQuit())
        {
            ExitGame();
        }
#endif
    }

    // 저장을 마친 게임을 끈다(에디터에서는 Application.Quit이 무시되므로 플레이 모드를 끔)
    private static void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // 저장을 마치고 부팅 화면의 시작 메뉴로 돌아간다(signsOut이면 로그아웃도 함)
    private async Task ReturnToMenuAsync(bool signsOut)
    {
        try
        {
            // 마지막 진행을 저장(오래 걸리면 PC에 남긴 진행으로 넘어감)
            if (_saver != null)
            {
                await Task.WhenAny(_saver.FinishAsync(), Task.Delay(TimeSpan.FromSeconds(MaxQuitSeconds)));
            }

            if (signsOut)
            {
                await _account.SignOutAsync();
            }
        }
        catch (Exception exception)
        {
            // 저장이나 로그아웃에 실패해도 시작 메뉴로는 돌아감(PC에 남긴 진행은 그대로)
            Debug.LogException(exception);
        }

        // 씬을 다시 불러 모든 pane과 게임 상태를 처음으로 되돌림
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 끄기 전에 마지막 진행을 저장할 때까지 기다리게 한다
    private bool OnWantsToQuit()
    {
        if (_saver == null || _canQuit)
        {
            return true;
        }

        if (_finishing == null)
        {
            // 창이 뒤에 있어도 저장이 끝나면 꺼지게 함
            Application.runInBackground = true;
            _finishing = _saver.FinishAsync();
            _canQuit = _finishing.IsCompleted;
        }

        return _canQuit;
    }

    // 저장하지 못한 이유나 다시 저장된 것을 알린다(다시 시도해도 문구가 같으면 반복하지 않음)
    private void NotifySaveStatus()
    {
        string status = SaveStatusText.Get(_saver.Error);
        if (status != _saveStatus)
        {
            _saveStatus = status;
            SaveStatusChanged?.Invoke(status);
        }
    }
}
