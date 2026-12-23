using System;
using System.Globalization;

// 숫자와 시간을 터미널에 보일 글자로 바꾸는 클래스
public static class TerminalFormat
{
    // 소수 오차로 0.3이 0.2로 내려가 보이지 않게 하는 허용치
    private const double DisplayTolerance = 1e-6;

    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;

    // 가진 것보다 많아 보이지 않도록 소수점 아래를 버리고 천 단위로 끊어 표시한다
    public static string Number(double value, int decimals = 0)
    {
        double scale = Math.Pow(10d, decimals);
        double floored = Math.Floor(value * scale + DisplayTolerance) / scale;
        return floored.ToString($"N{decimals}", CultureInfo.InvariantCulture);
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
