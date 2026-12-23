using System;
using System.Collections.Generic;

// 새로 생긴 버그에 붙일 위치와 한 줄 설명을 고르는 클래스
public static class BugCatalog
{
    // 버그가 생기는 줄 번호의 최댓값
    private const int MaxLine = 999;

    // 가끔 나와 게임 속 게임을 암시하는 파일
    private const string HiddenFile = "sudomakegame.c";

    // 심각도별 파일과 설명(info bugs의 좁은 화면에 들어가도록 설명은 30자 이하)
    private static readonly Sample[] MinorSamples =
    {
        new("audio.c", "unused variable 'vol'"),
        new("ui.c", "typo in settings label"),
        new("render.c", "sprite flickers for one frame"),
        new("input.c", "implicit int conversion"),
        new("save.c", "missing newline at end of file"),
        new("physics.c", "comment says TODO since 2019"),
        new("ui.c", "button is 1px off center"),
        new("audio.c", "footstep sound plays twice"),
    };

    private static readonly Sample[] NormalSamples =
    {
        new("ui.c", "off-by-one in menu index"),
        new("save.c", "file handle is never closed"),
        new("physics.c", "player sticks to walls"),
        new("render.c", "memory leak in texture cache"),
        new("input.c", "key repeat drops inputs"),
        new("audio.c", "race condition in mixer"),
    };

    private static readonly Sample[] CriticalSamples =
    {
        new("physics.c", "segfault in update_velocity"),
        new("save.c", "double free in save_write"),
        new("render.c", "null pointer in draw_sprite"),
        new("ui.c", "stack overflow in ui_layout"),
        new("audio.c", "buffer overflow in audio_mix"),
    };

    // 오픈 소스 기여자가 보낸 코드의 파일
    private static readonly string[] ContributedFiles =
    {
        "contrib/mods.c", "contrib/i18n.c", "contrib/maps.c", "contrib/skins.c", "contrib/fonts.c",
    };

    // 모든 설명(화면 폭 확인용)
    public static IEnumerable<string> Descriptions
    {
        get
        {
            foreach (Sample[] samples in new[] { MinorSamples, NormalSamples, CriticalSamples })
            {
                foreach (Sample sample in samples)
                {
                    yield return sample.Description;
                }
            }
        }
    }

    // 심각도에 맞는 버그를 하나 만든다(기여자의 버그는 항상 contrib/에 생김)
    public static Bug Create(int id, BugSeverityBalance severity, bool isContributed, double hiddenChance, Random random)
    {
        Sample[] samples = GetSamples(severity.Severity);
        Sample sample = samples[random.Next(samples.Length)];

        // 설명은 그대로 두고 파일만 바꿈
        string file = sample.File;
        if (isContributed)
        {
            file = ContributedFiles[random.Next(ContributedFiles.Length)];
        }
        else if (random.NextDouble() < hiddenChance)
        {
            file = HiddenFile;
        }

        return new Bug(id, severity, $"{file}:{random.Next(1, MaxLine + 1)}", sample.Description);
    }

    private static Sample[] GetSamples(BugSeverity severity)
    {
        return severity switch
        {
            BugSeverity.Minor => MinorSamples,
            BugSeverity.Normal => NormalSamples,
            BugSeverity.Critical => CriticalSamples,
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "설명이 없는 심각도입니다."),
        };
    }

    // 버그가 생길 파일과 설명
    private readonly struct Sample
    {
        public string File { get; }
        public string Description { get; }

        public Sample(string file, string description)
        {
            File = file;
            Description = description;
        }
    }
}
