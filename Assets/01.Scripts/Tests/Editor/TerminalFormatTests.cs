using NUnit.Framework;

// 게임 화면의 숫자가 GDD 2장의 축약 표기를 따르는지 확인하는 테스트
public class TerminalFormatTests
{
    [TestCase("user", 4, "user")]
    [TestCase("abcdefghijklmnopqrst", 20, "abcdefghijklmnopqrst")]
    [TestCase("abcdefghijklmnopqrst", 9, "abcdefg..")]
    [TestCase("abcdefghijklmnopqrst", -3, "ab..")]
    public void ShortenName_CutsOnlyLongNames(string name, int maxLength, string expected)
    {
        Assert.That(TerminalFormat.ShortenName(name, maxLength), Is.EqualTo(expected));
    }

    // GDD 예: 999 / 1.24k / 12.4k / 124k / 1.24M / 20.0M / 1.50B / 1.00T, 아래 자리는 버림
    [TestCase(999d, "999")]
    [TestCase(999.9d, "999")]
    [TestCase(1000d, "1.00k")]
    [TestCase(1240d, "1.24k")]
    [TestCase(1999d, "1.99k")]
    [TestCase(12400d, "12.4k")]
    [TestCase(124000d, "124k")]
    [TestCase(999999d, "999k")]
    [TestCase(1240000d, "1.24M")]
    [TestCase(20000000d, "20.0M")]
    [TestCase(1500000000d, "1.50B")]
    [TestCase(1e12, "1.00T")]
    [TestCase(-1240d, "-1.24k")]
    public void Number_AbbreviatesFromThousand(double value, string expected)
    {
        Assert.That(TerminalFormat.Number(value), Is.EqualTo(expected));
    }

    [Test]
    public void Number_BelowThousand_KeepsDecimals()
    {
        Assert.That(TerminalFormat.Number(1.329d, 2), Is.EqualTo("1.32"));
        Assert.That(TerminalFormat.Number(0.3d, 1), Is.EqualTo("0.3"));
    }

    [Test]
    public void Compact_RoundsUpCostsAndKeepsSign()
    {
        // 비용은 실제보다 적어 보이지 않게 올림
        Assert.That(TerminalFormat.Compact(1999d, roundUp: true), Is.EqualTo("2.00k"));
        Assert.That(TerminalFormat.Compact(87.88d), Is.EqualTo("87.88"));
        Assert.That(TerminalFormat.Compact(1240d, "+0.0;-0.0"), Is.EqualTo("+1.24k"));
        Assert.That(TerminalFormat.Compact(-5d, "+0.0;-0.0"), Is.EqualTo("-5.0"));
    }
}
