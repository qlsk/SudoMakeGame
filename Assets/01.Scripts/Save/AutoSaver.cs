using System;
using System.Threading.Tasks;

// 정해진 간격마다, 그리고 구매·배포·포맷 직후에 진행을 저장하는 클래스
public class AutoSaver
{
    // 저절로 저장하는 간격(초)
    private const double IntervalSeconds = 30d;

    // 연달아 구매할 때 저장이 몰리지 않게 띄우는 최소 간격(초)
    private const double MinIntervalSeconds = 2d;

    // 저장에 실패했거나 다시 성공했을 때 알림
    public event Action ErrorChanged;

    private readonly ISaveStore _store;
    private readonly Func<SaveData> _capture;

    // 진행 중인 저장(한 번에 하나만 함)
    private Task _saving = Task.CompletedTask;

    // 마지막 저장을 시작한 뒤 흐른 시간과 곧바로 저장할 일이 있는지 여부
    private double _elapsedSeconds;
    private bool _isRequested;

    // 마지막 저장이 실패한 이유(성공했으면 null)
    public Exception Error { get; private set; }

    // 다른 곳에서 로그인해 더 저장하지 않는지 여부
    public bool IsStopped => Error is ServerException { Error: ServerError.SavedElsewhere };

    // capture는 저장할 때마다 지금 진행을 담아 돌려준다
    public AutoSaver(ISaveStore store, Func<SaveData> capture)
    {
        _store = store;
        _capture = capture;
    }

    // 구매, 배포, 포맷 직후에 저장하도록 예약한다
    public void Request()
    {
        _isRequested = true;
    }

    // 흐른 시간만큼 진행하고 저장할 때가 되었으면 저장을 시작한다
    public void Tick(double deltaTime)
    {
        _elapsedSeconds += deltaTime;
        bool isDue = _elapsedSeconds >= (_isRequested ? MinIntervalSeconds : IntervalSeconds);
        if (isDue && _saving.IsCompleted && !IsStopped)
        {
            _saving = SaveAsync();
        }
    }

    // 게임을 끄기 전에 마지막 진행을 저장한다(먼저 PC에 남기므로 도중에 꺼져도 진행이 남음)
    public async Task FinishAsync()
    {
        SaveToDisk();
        await _saving;

        // 기다리던 저장이 끝나면서 PC에 남긴 진행을 지웠을 수 있으므로 다시 남김
        SaveToDisk();
        if (!IsStopped)
        {
            await SaveAsync();
        }
    }

    // 서버를 기다리지 않고 PC에 진행을 남긴다
    public void SaveToDisk()
    {
        if (IsStopped)
        {
            return;
        }

        try
        {
            _store.SaveToDisk(_capture());
        }
        catch (Exception exception)
        {
            SetError(exception);
        }
    }

    // 저장하고 결과를 기록한다(저장에 실패해도 게임은 계속되어야 하므로 오류를 모두 받음)
    private async Task SaveAsync()
    {
        _elapsedSeconds = 0d;
        _isRequested = false;
        try
        {
            await _store.SaveAsync(_capture());
            SetError(null);
        }
        catch (Exception exception)
        {
            SetError(exception);
        }
    }

    private void SetError(Exception error)
    {
        bool isChanged = error?.Message != Error?.Message;
        Error = error;
        if (isChanged)
        {
            ErrorChanged?.Invoke();
        }
    }
}
