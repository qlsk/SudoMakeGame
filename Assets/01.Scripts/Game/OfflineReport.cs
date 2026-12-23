using System.Collections.Generic;

// 게임을 꺼 둔 동안 지난 시간과 바뀐 재화, 끝난 빌드, 배포 횟수를 모은 결과
public class OfflineReport
{
    // 진행하기 전의 재화 양(밸런스 데이터의 재화 순서)
    private readonly List<ResourceAmount> _before = new();

    // 바뀐 재화와 바뀐 양(밸런스 데이터의 재화 순서, 늘면 양수)
    private readonly List<ResourceAmount> _changes = new();

    private readonly int _buildCountBefore;
    private readonly int _releaseCountBefore;
    private readonly int _bugCountBefore;

    // 꺼 둔 시간(초)
    public double Seconds { get; }

    // 꺼 둔 동안 끝난 빌드와 배포 횟수, 버그 수 변화
    public int CompletedBuilds { get; private set; }
    public int Releases { get; private set; }
    public int BugChange { get; private set; }

    public IReadOnlyList<ResourceAmount> Changes => _changes;

    // 진행하기 전의 상태를 기억해 둔다
    public OfflineReport(GameState state, double seconds)
    {
        Seconds = seconds;
        _buildCountBefore = state.BuildCount;
        _releaseCountBefore = state.TotalReleases;
        _bugCountBefore = state.Bugs.Items.Count;
        foreach (ResourceBalance resource in state.Balance.Resources)
        {
            _before.Add(new ResourceAmount(resource.Type, state.GetAmount(resource.Type)));
        }
    }

    // 진행한 뒤의 상태와 비교해 바뀐 것을 기록한다
    public void Finish(GameState state)
    {
        CompletedBuilds = state.BuildCount - _buildCountBefore;
        Releases = state.TotalReleases - _releaseCountBefore;
        BugChange = state.Bugs.Items.Count - _bugCountBefore;

        // 늘거나 줄어든 재화만 남김
        _changes.Clear();
        foreach (ResourceAmount before in _before)
        {
            double change = state.GetAmount(before.Type) - before.Amount;
            if (change != 0d)
            {
                _changes.Add(new ResourceAmount(before.Type, change));
            }
        }
    }
}
