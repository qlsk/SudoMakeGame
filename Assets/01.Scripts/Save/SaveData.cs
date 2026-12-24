using System.Collections.Generic;

// 저장하는 게임 진행 전체(JSON으로 바꿔 PC나 Supabase에 넣음)
// 재화와 스킬은 enum 이름으로 저장되므로 이미 쓴 이름은 바꾸지 않는다
public class SaveData
{
    // 저장 형식이 바뀌면 올리는 번호(2: 재화를 줄이고 스킬트리로 바꿈, 1은 이어서 할 수 없음)
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    // README.txt를 읽었는지, stats를 실행했는지 여부
    public bool HasReadReadme { get; set; }
    public bool HasRunStats { get; set; }

    // 재화의 현재 양과 스킬 레벨
    public Dictionary<ResourceType, double> Amounts { get; set; } = new();
    public Dictionary<SkillType, int> SkillLevels { get; set; } = new();

    // 해금과 엔딩 통계에 쓰는 기록
    public double TotalCode { get; set; }
    public int BuildCount { get; set; }
    public int ReleaseCount { get; set; }

    // 배포하고 남은 패키지가 다음 빌드를 기다리는지 여부(이 기록이 없던 예전 저장이면 false)
    public bool IsReleaseLocked { get; set; }

    // 직접 타이핑한 키 수
    public long TotalKeystrokes { get; set; }

    // 버그 목록
    public BugListSaveData Bugs { get; set; } = new();

    // 진행 중인 빌드를 저장하던 예전 저장에만 있는 값(새로 저장할 때는 항상 null)
    public BuildSaveData Build { get; set; }

    // CI로 다음 빌드를 자동으로 시작할지 여부
    public bool IsCiEnabled { get; set; } = true;

    // 관리자 암호, zip 비밀번호, design_note.txt를 꺼냈는지 여부
    public string AdminPassword { get; set; }
    public string ZipPassword { get; set; }
    public bool HasExtractedNote { get; set; }

    // build.log의 마지막 줄들(첫 빌드 전이면 null)
    public string BuildLog { get; set; }

    // 화면 배치와 pane마다 실행하던 프로그램(이 기록이 없던 예전 저장이면 null)
    public PaneSaveData Layout { get; set; }
}
