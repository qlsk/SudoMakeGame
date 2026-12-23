// 재화를 stats의 어느 상자에 보일지 정하는 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum StatsSection
{
    Resource = 0, // 재화 상자
    Ability = 1, // 능력치 상자
    Buff = 2, // 장비 상자에 배율과 함께 보이는 버프
}
