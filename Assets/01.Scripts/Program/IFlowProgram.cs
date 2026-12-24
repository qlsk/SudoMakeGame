// 타이핑으로 몰입을 채우는 프로그램(IProgram과 함께 구현하면 몰입 단계만큼 pane이 밝아짐)
public interface IFlowProgram
{
    // 지금 치는 키가 몰입을 채우는지 여부
    bool FillsFlow { get; }
}
