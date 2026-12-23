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

    protected override void Awake()
    {
        base.Awake();

        // 중복되어 제거되는 인스턴스는 상태를 만들지 않음
        if (Instance == this)
        {
            State = new GameState(_balance);
        }
    }

    private void Update()
    {
        // 초당 증가와 패널티 적용
        State.Tick(Time.deltaTime);
    }
}
