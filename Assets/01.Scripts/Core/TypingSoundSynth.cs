using System;

// 외부 음원 없이 기계식 키보드 같은 짧은 타건음 샘플을 만드는 클래스
public static class TypingSoundSynth
{
    // 샘플 하나의 길이(초)
    private const double Seconds = 0.045d;

    // 클릭이 줄어드는 빠르기와 낮은 울림의 주파수 범위(Hz)
    private const double Decay = 140d;
    private const double MinToneHz = 180d;
    private const double MaxToneHz = 320d;

    // 잡음(딸깍)과 울림(통)의 비율
    private const double NoiseWeight = 0.6d;
    private const double ToneWeight = 0.4d;

    // seed마다 조금씩 다른 타건음 하나를 -1~1 값으로 만든다
    public static float[] Create(int seed, int sampleRate)
    {
        // seed로 울림의 높이와 잡음을 정함
        Random random = new(seed);
        double toneHz = MinToneHz + (random.NextDouble() * (MaxToneHz - MinToneHz));
        int length = (int)(Seconds * sampleRate);
        float[] samples = new float[length];

        // 잡음과 낮은 울림을 섞고 빠르게 줄어들게 함
        for (int i = 0; i < length; i++)
        {
            double time = (double)i / sampleRate;
            double envelope = Math.Exp(-Decay * time);
            double noise = (random.NextDouble() * 2d) - 1d;
            double tone = Math.Sin(2d * Math.PI * toneHz * time);
            samples[i] = (float)(envelope * ((NoiseWeight * noise) + (ToneWeight * tone)));
        }

        return samples;
    }
}
