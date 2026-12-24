// 관리자 암호의 단서가 담긴 숨김 파일과 build.log 줄의 내용을 만드는 클래스(GDD 6.2)
public static class SecretText
{
    // build.log에서 마지막 조각을 찾는 검색어
    public const string BuildIdKeyword = "BUILD_ID";

    // .secret.zip을 cat으로 읽었을 때 보이는 깨진 글자
    public const string ZipContent = "PK▒▒▒▒▒▒▒▒design_note.txt▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒PK▒▒▒▒";

    // 앞 조각과 zip 비밀번호를 남긴 개발자의 명령어 기록
    public static string BuildBashHistory(AdminSecret secret)
    {
        return string.Join(
            "\n",
            "cat README.txt",
            "./bin/code",
            "./bin/build",
            "vim design_note.txt",
            $"export ZIP_PASS={secret.ZipPassword}",
            "zip -e -P \"$ZIP_PASS\" .secret.zip design_note.txt",
            "rm design_note.txt",
            $"echo '{secret.FormatPiece(0)}' > /tmp/admin_pass",
            "rm /tmp/admin_pass",
            "history -c");
    }

    // .secret.zip 안의 기획 메모(가운데 조각, grep 검색어, 최종 명령어)
    public static string BuildDesignNote(AdminSecret secret)
    {
        return string.Join(
            "\n",
            "SudoMakeGame 기획 메모",
            "======================",
            string.Empty,
            "- 플레이어는 터미널 하나로 게임을 만든다.",
            "- 관리자 암호는 세 조각으로 나눠 숨긴다.",
            string.Empty,
            $"관리자 암호 가운데: {secret.FormatPiece(1)}",
            string.Empty,
            $"마지막 조각은 처음 빌드할 때 logs/build.log의 {BuildIdKeyword} 줄에 적어 두었다.",
            "로그가 길어지면 눈으로는 못 찾으니 검색할 것.",
            string.Empty,
            "암호를 다 모으면 sudo make game 으로 게임을 완성한다.");
    }

    // build.log에 첫 빌드 때 한 번 남기는 뒷 조각 줄
    public static string BuildBuildIdLine(AdminSecret secret)
    {
        return $"{BuildIdKeyword}: {secret.FormatPiece(2)}";
    }
}
