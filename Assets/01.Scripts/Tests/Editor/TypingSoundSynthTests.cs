using System;
using System.Linq;
using NUnit.Framework;

// 타건음 샘플이 짧고, 소리 범위를 넘지 않고, 샘플마다 다르게 만들어지는지 확인하는 테스트
public class TypingSoundSynthTests
{
    private const int SampleRate = 44100;

    [Test]
    public void Create_IsShortAndWithinRange()
    {
        float[] samples = TypingSoundSynth.Create(0, SampleRate);
        Assert.That(samples.Length, Is.GreaterThan(0).And.LessThan(SampleRate / 10));
        Assert.That(samples.All(sample => Math.Abs(sample) <= 1f), Is.True);

        // 끝으로 갈수록 소리가 거의 사라짐
        Assert.That(Math.Abs(samples[^1]), Is.LessThan(0.01f));
    }

    [Test]
    public void Create_DiffersBySeedAndRepeatsWithSameSeed()
    {
        Assert.That(TypingSoundSynth.Create(1, SampleRate), Is.EqualTo(TypingSoundSynth.Create(1, SampleRate)));
        Assert.That(TypingSoundSynth.Create(1, SampleRate), Is.Not.EqualTo(TypingSoundSynth.Create(2, SampleRate)));
    }
}
