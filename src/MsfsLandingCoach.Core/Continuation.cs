namespace MsfsLandingCoach.Core;

public static class Continuation
{
    public static bool Passed(int score, int scoreMinimum)
    {
        var minimum = Math.Clamp(scoreMinimum, 0, 100);
        return score >= minimum;
    }

    public static TimeSpan DebriefWait(int score) =>
        TimeSpan.FromSeconds(score >= 90 ? 10 : 8);
}
