// docs/에 있는 README.txt의 내용(Docs/GDD.md 9장 원문). 조작법은 help가, 관리자 암호는 탐색으로 알게 되므로 적지 않음
public static class ReadmeText
{
    private static readonly string[] Lines =
    {
        "==============================",
        "SudoMakeGame - GUIDE",
        "==============================",
        "",
        "당신은 이 터미널에서 게임을 만드는 개발자입니다.",
        "",
        "[TODO]",
        "1. 코드 작성      ./bin/code 에서 아무 키나 눌러 코드 획득",
        "2. 게임 빌드      코드를 모아 패키지를 만듭니다",
        "3. 게임 배포      패키지를 팔아 돈과 팬을 얻습니다",
        "4. 성장           재화를 사용하여 성장",
        "",
        "[Tip]",
        "새 프로그램은 조건을 채우면 bin/ 폴더에 하나씩 생깁니다.",
        "ls bin 으로 자주 확인하세요.",
        "",
        "쉬지 않고 치면 몰입이 올라 코드가 더 많이 쌓입니다.",
        "빌드하는 화면에서도 키를 치면 빌드가 빨라집니다.",
    };

    // README.txt 내용
    public static string Content => string.Join("\n", Lines);
}
