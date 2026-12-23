using System;
using System.Globalization;

// 글자 폭이 다른 한글이 섞여도 터미널의 칸을 맞추게 해 주는 클래스
public static class TerminalColumns
{
    // 영문 한 글자의 폭(CascadiaMono, 글자 크기에 대한 비율)
    public const float CharacterWidth = 0.5859f;

    // 한글 음절 범위(D2Coding 한 글자의 폭은 글자 크기와 같음)
    private const char HangulFirst = '가';
    private const char HangulLast = '힣';

    // 글자가 차지하는 칸 수를 올림해서 구한다
    public static int Measure(string text)
    {
        float width = 0f;
        foreach (char c in text)
        {
            width += c >= HangulFirst && c <= HangulLast ? 1f / CharacterWidth : 1f;
        }

        return (int)Math.Ceiling(width);
    }

    // 뒤에 오는 글자를 줄의 column번째 칸에서 시작하게 하는 태그를 만든다
    public static string At(int column)
    {
        return string.Format(CultureInfo.InvariantCulture, "<pos={0:0.####}em>", column * CharacterWidth);
    }
}
