// 버그 하나가 지금 어떻게 되었는지
public enum BugState
{
    Open, // 목록에 남아 있음
    Fixed, // 고쳐짐
    Shipped, // 빌드에 들어가 패키지와 함께 나감
    Wontfix, // 버그가 아니라 기능이라고 선언함
}
