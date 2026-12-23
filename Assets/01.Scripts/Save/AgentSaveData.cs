using System.Collections.Generic;

// 저장하는 AI Agent의 수와 업무 배치
public class AgentSaveData
{
    public int Count { get; set; }
    public Dictionary<AgentTask, int> Assigned { get; set; } = new();

    // 마지막으로 배포한 뒤 일한 시간
    public double ReleaseProgress { get; set; }
}
