using System.Collections.Generic;

// 저장하는 진행 중인 빌드 하나(시작할 때 정해진 계획과 흐른 시간)
public class BuildSaveData
{
    public GameScale Scale { get; set; }

    // 넣은 재료
    public int Ideas { get; set; }
    public int Assets { get; set; }
    public int Modules { get; set; }

    // 비용과 시간
    public double RequiredCode { get; set; }
    public Dictionary<ResourceType, double> Costs { get; set; } = new();
    public double Seconds { get; set; }
    public double ElapsedSeconds { get; set; }

    // 생산 개수를 정하는 값
    public double Quality { get; set; }
    public double ProductionFactor { get; set; }
    public double EngineFactor { get; set; }
    public double BugFactor { get; set; }

    // 들어간 버그와 테스트 케이스로 막은 개수
    public List<BugSaveData> Bugs { get; set; } = new();
    public int BlockedBugs { get; set; }

    // AI 빌드와 할루시네이션
    public bool IsByAgent { get; set; }
    public bool IsHallucinating { get; set; }
    public bool IsHallucinationBlocked { get; set; }

    // 끝나면 얻는 것
    public int Packages { get; set; }
    public double KnowHow { get; set; }
    public double Reputation { get; set; }
    public double DebtReduction { get; set; }
    public double DebtIncrease { get; set; }
}
