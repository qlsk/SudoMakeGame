using System.Collections.Generic;

// docs/에 있는 README.txt의 내용(Docs/GDD.md 9장 원문)
public static class ReadmeText
{
    // 화면 분할 안내 앞부분
    private static readonly string[] HeadLines =
    {
        "==============================",
        "SudoMakeGame - README",
        "==============================",
        "",
        "이 터미널에서 명령어를 입력해 시스템을 탐색하세요.",
        "막히면 언제든 'help'를 입력하세요.",
        "",
        "흰색      일반 파일 (README.txt)    cat으로 읽을 수 있습니다",
        "파란색    폴더 (docs/)              cd로 들어갈 수 있습니다",
        "초록색    실행 파일 (bin/code)      ./bin/code 처럼 실행할 수 있습니다",
        "하늘색    바로가기",
        "빨간색    압축파일                  unzip으로 풀 수 있습니다",
        "보라색    이미지, 미디어",
        "",
        "[기본 명령어]",
        "help              사용 가능한 명령어 보기",
        "ls                현재 폴더의 파일 목록",
        "cd <폴더>         폴더 이동 (.. 는 상위 폴더)",
        "cat <파일>        파일 내용 읽기",
        "clear             화면 지우기",
        "",
        "[입력]",
        "Tab               명령어, 파일 이름 자동 완성",
        "↑ / ↓             이전에 입력한 명령어 불러오기",
        "Ctrl + U          입력 중인 줄 지우기",
        "Ctrl + L          화면 지우기",
        "PgUp / PgDn       화면 위아래로 스크롤",
        "",
        "[실행 제어]",
        "Ctrl + X          실행 중인 프로그램 중단",
        "",
        "[복사 / 붙여넣기]",
        "Ctrl + C          복사",
        "Ctrl + V          붙여넣기",
        "",
    };

    // 화면 분할 안내(터미널 지식을 배운 뒤에만 표시)
    private static readonly string[] PaneLines =
    {
        "[화면 분할]",
        "Ctrl + T          화면 추가",
        "Ctrl + W          현재 화면 닫기",
        "Ctrl + Tab        다음 화면으로 이동",
        "Ctrl + Shift + Tab  이전 화면으로 이동",
        "",
    };

    // 화면 분할 안내 뒷부분
    private static readonly string[] FootLines =
    {
        "※ 모든 파일이 눈에 보이는 것은 아닙니다.",
    };

    // README.txt 내용을 만든다
    public static string Build(bool showPaneSection)
    {
        // 앞부분, 화면 분할 안내(배운 뒤에만), 뒷부분 순서로 이어 붙임
        List<string> lines = new(HeadLines);
        if (showPaneSection)
        {
            lines.AddRange(PaneLines);
        }

        lines.AddRange(FootLines);
        return string.Join("\n", lines);
    }
}
