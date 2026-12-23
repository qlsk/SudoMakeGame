using System.Collections.Generic;

// 저장하는 버그 목록과 버그가 생기고 고쳐지던 진행량
public class BugListSaveData
{
    // 남아 있는 버그와 다음 배포의 팬을 줄일 wontfix 버그
    public List<BugSaveData> Items { get; set; } = new();
    public List<BugSaveData> Wontfixes { get; set; } = new();

    // 다음에 생길 버그의 ID
    public int NextId { get; set; } = 1;

    public double ContributedProgress { get; set; }
    public double AutoFixProgress { get; set; }
}
