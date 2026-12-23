// 초당 생산량에 추가로 곱하는 현재 수치의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum ProductionScaling
{
    None = 0, // 곱하지 않음
    SquareRootOfFans = 1, // √팬
    MarketingPower = 2, // 홍보력
    Engine = 3, // 보유한 엔진
}
