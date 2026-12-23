// 재화와 능력치의 종류(능력치도 비용으로 쓰고 다시 차오르므로 재화와 같이 다룸)
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum ResourceType
{
    Code = 0, // 코드
    Package = 1, // 패키지
    Money = 2, // 돈
    Fans = 3, // 누적 팬(쓰지 않고 쌓이기만 함)
    Asset = 4, // 에셋
    Idea = 5, // 아이디어
    PermissionFragment = 6, // 권한 조각
    CodingPower = 7, // 코딩력
    PlanningPower = 8, // 기획력
    MarketingPower = 9, // 홍보력
    KnowHow = 10, // 노하우
    Reputation = 11, // 평판
    Module = 12, // 모듈
    Wishlist = 13, // 위시리스트
    TestCase = 14, // 테스트 케이스
    PlayData = 15, // 플레이 데이터
    Research = 16, // 연구
    Engine = 17, // 엔진
    TechnicalDebt = 18, // 기술 부채(쌓일수록 나쁨)
    Caffeine = 19, // 카페인(남아 있는 동안 코딩 버프)
}
