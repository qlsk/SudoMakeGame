using Newtonsoft.Json;

// 저장하는 화면 배치의 한 칸(둘로 나뉘었으면 First와 Second, 아니면 pane 하나)
public class PaneSaveData
{
    // 나뉜 칸이면 앞쪽(왼쪽·위)과 뒤쪽(오른쪽·아래) 칸, 위아래로 나뉘었는지 여부
    public PaneSaveData First { get; set; }
    public PaneSaveData Second { get; set; }
    public bool IsVerticalSplit { get; set; }

    // pane이면 실행하던 프로그램(셸이면 null)과 활성 pane이었는지 여부
    public string Program { get; set; }
    public bool IsFocused { get; set; }

    [JsonIgnore] public bool IsSplit => First != null && Second != null;
}
