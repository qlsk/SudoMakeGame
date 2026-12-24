// 재화의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum ResourceType
{
    Code = 0, // 코드
    Package = 1, // 패키지
    Money = 2, // 돈
    Fans = 3, // 누적 팬(쓰지 않고 쌓이기만 함)
}
