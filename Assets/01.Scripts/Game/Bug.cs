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

    public Bug(int id, BugSeverityBalance balance, string location, string description)
    {
        Id = id;
        Balance = balance;
        Location = location;
        Description = description;
    }
}
