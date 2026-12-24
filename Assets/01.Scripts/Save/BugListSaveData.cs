using System.Collections.Generic;

// 저장하는 버그 목록
public class BugListSaveData
{
    // 남아 있는 버그
    public List<BugSaveData> Items { get; set; } = new();

    // 다음에 생길 버그의 ID
    public int NextId { get; set; } = 1;
}
