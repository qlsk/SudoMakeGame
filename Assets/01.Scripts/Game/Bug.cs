using System.Linq;

// 버그 하나의 위치, 심각도, 수정 진행량
public class Bug
{
    public int Id { get; }

    // 심각도와 그에 따른 영향, 수정 보상
    public BugSeverityBalance Balance { get; }
    public BugSeverity Severity => Balance.Severity;

    // 파일:줄 형식의 위치와 한 줄 설명
    public string Location { get; }
    public string Description { get; }

    // 지금 상태(다른 pane에서 고치던 버그가 사라졌는지 확인할 때 씀)
    public BugState State { get; set; }

    // 지금까지 수정한 양(중단해도 남음)
    public double FixProgress { get; set; }

    // 멀티태스킹으로 고쳐 받은 코드(다른 방법으로 고쳤으면 0)
    public double SideReward { get; set; }

    public Bug(int id, BugSeverityBalance balance, string location, string description)
    {
        Id = id;
        Balance = balance;
        Location = location;
        Description = description;
    }

    // 저장할 내용을 담아 돌려준다(목록에는 남아 있는 버그만 있으므로 상태는 담지 않음)
    public BugSaveData Capture()
    {
        return new BugSaveData
        {
            Id = Id,
            Severity = Severity,
            Location = Location,
            Description = Description,
            FixProgress = FixProgress,
        };
    }

    // 저장한 버그를 되살린다
    public static Bug Restore(BalanceData balance, BugSaveData data)
    {
        BugSeverityBalance severity = balance.BugSeverities.First(item => item.Severity == data.Severity);
        return new Bug(data.Id, severity, data.Location, data.Description)
        {
            FixProgress = data.FixProgress,
        };
    }
}
