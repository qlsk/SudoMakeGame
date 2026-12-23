using System;
using UnityEngine;

// 밸런스 데이터로 게임 상태를 만들고 매 프레임 시간을 흐르게 하는 클래스
[DefaultExecutionOrder(-100)]
public class GameManager : SingletonBehaviour<GameManager>
{
    // 게임 전체가 함께 쓰는 밸런스 수치
    [SerializeField] private BalanceData _balance;

    public BalanceData Balance => _balance;

    // 현재 게임 상태(재화, 능력치, 지식, 업그레이드)
    public GameState State { get; private set; }

    // 모든 pane이 함께 쓰는 가상 파일 시스템
    public VirtualFileSystem FileSystem { get; } = new();

    // 부팅 화면에서 진행을 불러와 게임을 시작했는지 여부(시작하기 전에는 시간이 흐르지 않음)
    public bool HasStarted { get; private set; }

    // 불러올 때 꺼 둔 시간만큼 적용한 진행 결과(처음 시작했거나 시각이 없던 저장이면 null)
    public OfflineReport OfflineReport { get; private set; }

    protected override void Awake()
    {
        base.Awake();

        // 중복되어 제거되는 인스턴스는 상태를 만들지 않음
        if (Instance == this)
        {
            State = new GameState(_balance);
            FileSystem.InstallSecrets(State.Secret);
        }
    }

    private void Update()
    {
        // 초당 증가와 패널티 적용
        if (HasStarted)
        {
            State.Tick(Time.deltaTime);
        }
    }

    // 불러온 진행으로 게임을 시작한다(null이면 처음부터)
    public void StartGame(SaveData data)
    {
        if (data != null)
        {
            // 깨진 데이터로 상태가 반만 바뀌지 않도록 압축부터 풂
            string buildLog = TextCompressor.Decompress(data.BuildLog);
            State.Restore(data);
            FileSystem.RestoreBuildLog(buildLog);

            // 불러온 암호로 단서를 다시 만듦
            FileSystem.InstallSecrets(State.Secret);

            // 게임을 꺼 둔 동안의 진행을 한꺼번에 적용
            if (data.SavedAt.HasValue)
            {
                double seconds = (DateTime.UtcNow - data.SavedAt.Value.ToUniversalTime()).TotalSeconds;
                OfflineReport = OfflineProgress.Apply(State, seconds);
            }
        }

        HasStarted = true;
    }

    // 처음 시작하는 진행을 만든다(진행도를 초기화할 때 저장하며 암호도 새로 정해짐)
    public static SaveData CreateNewSave(BalanceData balance)
    {
        SaveData data = new GameState(balance).Capture();
        data.SavedAt = DateTime.UtcNow;
        return data;
    }

    // 저장할 지금 진행을 담아 돌려준다
    public SaveData Capture()
    {
        SaveData data = State.Capture();
        data.SavedAt = DateTime.UtcNow;
        data.BuildLog = TextCompressor.Compress(FileSystem.GetBuildLog());
        return data;
    }
}
