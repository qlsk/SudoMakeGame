using System;
using System.Globalization;

// 숫자와 시간을 터미널에 보일 글자로 바꾸는 클래스
public static class TerminalFormat
{
    // 소수 오차로 0.3이 0.2로 내려가 보이지 않게 하는 허용치
    private const double DisplayTolerance = 1e-6;

    // 단위를 고를 때 쓰는 허용치(999,999가 1M으로 올라가지 않을 만큼 작게)
    private const double UnitTolerance = 1e-9;

    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;

    // 줄여서 쓰기 시작하는 값과 줄였을 때 남기는 유효숫자 수
    private const double AbbreviateFrom = 1000d;
    private const int SignificantDigits = 3;

    // 줄인 이름 끝에 붙이는 글자와, 아무리 좁아도 남기는 이름의 글자 수
    private const string Ellipsis = "..";
    private const int MinNameLength = 4;

    // 큰 단위부터 찾는 축약 단위(k만 소문자, 소문자 m은 밀리와 헷갈림)
    private static readonly (double Size, string Suffix)[] Units =
    {
        (1e12, "T"),
        (1e9, "B"),
        (1e6, "M"),
        (1e3, "k"),
    };

    // 가진 것보다 많아 보이지 않도록 아래 자리를 버려 표시한다(1,000부터는 1.24k처럼 유효숫자 3자리로 줄임)
    public static string Number(double value, int decimals = 0)
    {
        if (Math.Abs(value) + DisplayTolerance >= AbbreviateFrom)
        {
            return Abbreviate(value, false, false);
        }

        // 부호는 버린 크기 앞에 붙임
        string sign = value < 0d ? "-" : string.Empty;
        return sign + Round(Math.Abs(value), decimals, false).ToString($"F{decimals}", CultureInfo.InvariantCulture);
    }

    // 1,000보다 작으면 smallFormat 그대로, 크면 줄여서 표시한다(smallFormat이 +로 시작하면 양수에도 + 붙임)
    // 비용처럼 실제보다 적어 보이면 안 되는 값은 roundUp으로 줄일 때 올림
    public static string Compact(double value, string smallFormat = "0.##", bool roundUp = false)
    {
        return Math.Abs(value) + DisplayTolerance >= AbbreviateFrom
            ? Abbreviate(value, smallFormat.StartsWith("+"), roundUp)
            : value.ToString(smallFormat, CultureInfo.InvariantCulture);
    }

    // 값보다 크지 않은 가장 큰 단위로 나눈 뒤 유효숫자 3자리만 남긴다(예: 1.24k, 20.0M)
    private static string Abbreviate(double value, bool showsPlus, bool roundUp)
    {
        double size = Math.Abs(value);
        string sign = value < 0d ? "-" : showsPlus ? "+" : string.Empty;
        foreach ((double unitSize, string suffix) in Units)
        {
            double scaled = size / unitSize;
            if (scaled + UnitTolerance < 1d)
            {
                continue;
            }

            int integerDigits = (int)Math.Floor(Math.Log10(scaled + UnitTolerance)) + 1;
            int fractionDigits = Math.Max(0, SignificantDigits - integerDigits);
            double rounded = Round(scaled, fractionDigits, roundUp);
            return sign + rounded.ToString($"F{fractionDigits}", CultureInfo.InvariantCulture) + suffix;
        }

        throw new InvalidOperationException("1,000 이상이면 축약 단위가 있어야 합니다.");
    }

    // 소수 오차를 허용해 decimals 자리 아래를 버리거나 올린다
    private static double Round(double value, int decimals, bool roundUp)
    {
        double scale = Math.Pow(10d, decimals);
        return roundUp
            ? Math.Ceiling(value * scale - DisplayTolerance) / scale
            : Math.Floor(value * scale + DisplayTolerance) / scale;
    }

    // 이름이 최대 글자 수보다 길면 뒤를 줄여 표시한다(예: abcdefg..)
    public static string ShortenName(string name, int maxLength)
    {
        // 누구인지 알아볼 수 있게 앞 글자는 조금이라도 남김
        maxLength = Math.Max(maxLength, MinNameLength);
        return name.Length <= maxLength ? name : name.Substring(0, maxLength - Ellipsis.Length) + Ellipsis;
    }

    // 시간을 큰 단위 두 개까지 표시한다(예: 2시간, 8분 30초)
    public static string Duration(double seconds)
    {
        // 남은 시간이 0초로 먼저 보이지 않도록 올림
        long total = (long)Math.Ceiling(seconds - DisplayTolerance);
        long hours = total / SecondsPerHour;
        long minutes = total % SecondsPerHour / SecondsPerMinute;
        long rest = total % SecondsPerMinute;
        if (hours > 0)
        {
            return minutes > 0 ? $"{hours}시간 {minutes}분" : $"{hours}시간";
        }

        if (minutes > 0)
        {
            return rest > 0 ? $"{minutes}분 {rest}초" : $"{minutes}분";
        }

        return $"{rest}초";
    }
}
