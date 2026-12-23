using System;

// 게임을 꺼 둔 시간만큼 초당 증가와 패널티, 빌드, AI 업무를 한꺼번에 진행하는 클래스(GDD 4장 저장과 오프라인 진행)
public static class OfflineProgress
{
    // 켜 둔 채 기다린 것과 같아지도록 이 간격으로 나눠 진행(초)
    private const double StepSeconds = 1d;

    // 아주 오래 꺼 두었을 때 불러오기가 멈춘 것처럼 보이지 않게 하는 최대 반복 횟수(넘으면 간격을 늘림)
    private const int MaxSteps = 100000;

    // 꺼 둔 시간만큼 진행하고 무엇이 바뀌었는지 돌려준다(시간 제한 없이 한계치까지 쌓임)
    public static OfflineReport Apply(GameState state, double seconds)
    {
        OfflineReport report = new(state, Math.Max(0d, seconds));
        if (report.Seconds <= 0d)
        {
            return report;
        }

        // 너무 길면 반복 횟수가 MaxSteps를 넘지 않도록 간격을 늘림
        int steps = (int)Math.Min(MaxSteps, Math.Ceiling(report.Seconds / StepSeconds));
        double step = report.Seconds / steps;
        for (int i = 0; i < steps; i++)
        {
            state.Tick(step);
        }

        // 진행한 뒤의 값과 비교해 바뀐 것을 기록
        report.Finish(state);
        return report;
    }
}
