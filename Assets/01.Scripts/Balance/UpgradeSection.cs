// upgrade의 상점 표에서 업그레이드를 묶는 상자의 종류(값 순서대로 표시)
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum UpgradeSection
{
    Ability = 0, // 능력치
    Production = 1, // 생산
    Sales = 2, // 판매
    Research = 3, // 연구
    Development = 4, // 개발 방식
    Equipment = 5, // 장비
    Limit = 6, // 한계치
}
