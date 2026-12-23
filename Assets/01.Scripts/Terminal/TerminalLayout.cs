using System.Collections.Generic;

// 글자 조각들을 pane의 폭에 맞게 여러 줄로 나누는 클래스
public static class TerminalLayout
{
    // 조각을 구분 글자로 이어 폭에 맞는 줄로 나눈다(이어지는 줄은 구분 글자로 시작함, 예: + 평판 15)
    public static List<string> Wrap(IReadOnlyList<ColoredText> parts, int columns, string separator)
    {
        List<string> rows = new();
        string nextLead = separator.TrimStart();
        string plain = string.Empty;
        string rich = string.Empty;
        foreach (ColoredText part in parts)
        {
            // 이 조각까지 넣었을 때 폭을 넘으면 지금까지 모은 줄을 끝냄
            bool isFirst = plain.Length == 0;
            string joint = isFirst ? string.Empty : separator;
            if (!isFirst && TerminalColumns.Measure(plain + joint + part.Text) > columns)
            {
                rows.Add(rich);
                plain = string.Empty;
                rich = string.Empty;
                joint = nextLead;
            }

            plain += joint + part.Text;
            rich += joint + part;
        }

        if (plain.Length > 0)
        {
            rows.Add(rich);
        }

        return rows;
    }

    // 문장을 띄어쓰기 단위의 조각으로 나눈다
    public static List<ColoredText> SplitWords(string text, string color)
    {
        List<ColoredText> words = new();
        foreach (string word in text.Split(' '))
        {
            words.Add(new ColoredText(word, color));
        }

        return words;
    }
}
