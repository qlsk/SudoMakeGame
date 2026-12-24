// 암호 탐색 명령어를 여는 이정표의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum MilestoneType
{
    FileSystem = 0, // 파일 시스템(ls -a)
    Compression = 1, // 압축(unzip)
    RegularExpression = 2, // 정규표현식(grep)
}
