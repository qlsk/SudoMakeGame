using System;
using System.Collections.Generic;

// 저장하는 게임 진행 전체(JSON으로 바꿔 PC나 Supabase에 넣음)
// 재화, 지식, 업그레이드는 enum 이름으로 저장되므로 이미 쓴 이름은 바꾸지 않는다
public class SaveData
{
    // 저장 형식이 바뀌면 올리는 번호
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    // 저장한 시각(UTC, 시각이 없던 예전 저장이면 null). 다시 켤 때 꺼 둔 시간을 잼
    public DateTime? SavedAt { get; set; }

    // README.txt를 읽었는지 여부
    public bool HasReadReadme { get; set; }

    // 마지막으로 포맷한 뒤 stats를 실행했는지 여부(기록이 없던 예전 저장이면 null)
    public bool? HasRunStats { get; set; }

    // 재화와 능력치의 현재 양
    public Dictionary<ResourceType, double> Amounts { get; set; } = new();

    // 배운 지식, 업그레이드 레벨, 산 포맷 업그레이드
    public List<KnowledgeType> Knowledge { get; set; } = new();
    public Dictionary<UpgradeType, int> UpgradeLevels { get; set; } = new();
    public List<FormatUpgradeType> FormatUpgrades { get; set; } = new();

    // 해금과 보상 계산에 쓰는 기록
    public double PendingReputation { get; set; }
    public double TotalCode { get; set; }
    public int BuildCount { get; set; }
    public int ReleaseCount { get; set; }
    public int FormatCount { get; set; }

    // 엔딩 통계(포맷해도 남는 총 타이핑과 배포 횟수)
    public long TotalKeystrokes { get; set; }
    public int TotalReleases { get; set; }

    // 버그 목록, 진행 중인 빌드, AI Agent
    public BugListSaveData Bugs { get; set; } = new();
    public List<BuildSaveData> Builds { get; set; } = new();
    public AgentSaveData Agents { get; set; } = new();

    // 관리자 암호, zip 비밀번호, design_note.txt를 꺼냈는지 여부(암호가 없던 예전 저장이면 null)
    public string AdminPassword { get; set; }
    public string ZipPassword { get; set; }
    public bool HasExtractedNote { get; set; }

    // build.log의 마지막 줄들(첫 빌드 전이면 null)
    public string BuildLog { get; set; }
}
