// 저장하는 진행 중인 빌드(규모, 시작할 때 정해진 시간, 진행한 시간)
public class BuildSaveData
{
    public GameScale Scale { get; set; }
    public double Seconds { get; set; }
    public double ElapsedSeconds { get; set; }
}
