// 업그레이드와 재화가 화면에 나타나는 조건의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum UnlockCondition
{
    FirstRelease = 0, // 첫 배포
    Caffeine = 1, // 카페인 해금
    Knowledge = 2, // 지식 습득
    Code = 3, // code 해금
    FirstBuild = 4, // 첫 빌드
    Reboot = 5, // reboot 해금
}
