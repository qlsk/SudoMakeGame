using System;
using System.Linq;

// 시작한 빌드 하나의 진행 시간을 재고, 끝나면 패키지를 주고 중단하면 코드를 돌려주는 클래스
public class BuildJob
{
    private readonly GameState _state;

    public GameScaleBalance Scale { get; }

    // 시작할 때 정해진 빌드 시간(초). 빌드 중에 CPU를 사면 다음 빌드부터 빨라짐
    public double Seconds { get; }

    // 시작한 뒤 진행한 시간(초)
    public double ElapsedSeconds { get; private set; }

    // 끝난 빌드의 결과(끝나기 전에는 null). 패키지 수는 끝나는 순간의 스킬로 계산
    public BuildResult Result { get; private set; }

    public bool IsCompleted => Result != null;

    // 진행률(0~1)
    public double Progress => Seconds > 0d ? Math.Min(1d, ElapsedSeconds / Seconds) : 1d;

    public double RemainingSeconds => Math.Max(0d, Seconds - ElapsedSeconds);

    // 시작할 때 내는 코드
    private ResourceAmount Cost => GetCost(Scale);

    private BuildJob(GameState state, GameScaleBalance scale, double seconds)
    {
        _state = state;
        Scale = scale;
        Seconds = seconds;
    }

    // 규모를 빌드하는 데 드는 코드를 구한다
    public static ResourceAmount GetCost(GameScaleBalance scale)
    {
        return new ResourceAmount(ResourceType.Code, scale.RequiredCode);
    }

    // 지금 빌드를 시작하면 걸리는 시간을 구한다
    public static double GetSeconds(GameState state, GameScaleBalance scale)
    {
        return scale.BuildSeconds * state.BuildTimeMultiplier;
    }

    // 코드를 내고 빌드를 시작한다(이미 빌드 중이거나 코드가 모자라면 아무것도 내지 않고 false)
    public static bool TryStart(GameState state, GameScaleBalance scale, out BuildJob job)
    {
        job = null;
        if (state.CurrentBuild != null || !state.TrySpend(GetCost(scale)))
        {
            return false;
        }

        job = new BuildJob(state, scale, GetSeconds(state, scale));
        state.SetBuild(job);
        return true;
    }

    // 저장한 빌드를 되살린다(코드는 시작할 때 이미 냈음)
    public static BuildJob Restore(GameState state, BuildSaveData data)
    {
        GameScaleBalance scale = state.Balance.Scales.First(item => item.Scale == data.Scale);
        return new BuildJob(state, scale, data.Seconds) { ElapsedSeconds = data.ElapsedSeconds };
    }

    // 저장할 규모와 시간을 담아 돌려준다
    public BuildSaveData Capture()
    {
        return new BuildSaveData
        {
            Scale = Scale.Scale,
            Seconds = Seconds,
            ElapsedSeconds = ElapsedSeconds,
        };
    }

    // 시간만큼 진행하고, 다 되면 패키지를 준다
    public void Advance(double seconds)
    {
        if (IsCompleted)
        {
            return;
        }

        ElapsedSeconds += seconds;
        if (ElapsedSeconds >= Seconds)
        {
            Complete();
        }
    }

    // 빌드 화면에서 친 키 1번만큼 몰입을 채우고 빌드를 앞당긴다
    public void Type()
    {
        _state.RecordKeystroke();
        Advance(_state.Balance.BuildSecondsPerKey);
    }

    // 빌드를 중단하고 낸 코드를 돌려준다(이미 끝났거나 중단했으면 아무것도 하지 않음)
    public void Cancel()
    {
        if (_state.RemoveBuild(this))
        {
            _state.Refund(Cost);
        }
    }

    // 크리티컬을 한 번 판정해 패키지를 준다
    private void Complete()
    {
        Result = new BuildResult(_state, Scale, _state.RollBuildCritical());
        _state.RemoveBuild(this);
        _state.Add(ResourceType.Package, Result.Packages);
        _state.RecordBuild();

        // 크리티컬이 터졌으면 완료와 함께 알림
        _state.RaiseEffect(GameEffect.BuildComplete);
        if (Result.IsCritical)
        {
            _state.RaiseEffect(GameEffect.Critical);
        }
    }
}
