// 저장하는 버그 하나
public class BugSaveData
{
    public int Id { get; set; }
    public BugSeverity Severity { get; set; }
    public string Location { get; set; }
    public string Description { get; set; }
    public double FixProgress { get; set; }
}
