// 권한 조각으로 사는 포맷 업그레이드의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum FormatUpgradeType
{
    ListAll = 0, // ls -a
    Unzip = 1, // unzip
    Grep = 2, // grep
}
