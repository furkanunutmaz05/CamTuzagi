using UnityEngine;

public struct ScoreBreakdown
{
    public int Saved;
    public float Reduction;
    public int Spent;
    public int Remaining;
    public int Score;
    public int Stars;
}

public static class ScoreCalculator
{
    public const int PointsPerSavedBird = 100;
    public const int PenaltyPerSpentPoint = 10;
    public const int BonusPerRemainingPoint = 5;

    public static readonly float[] StarThresholds = { 0.5f, 0.75f, 0.9f };

    public static ScoreBreakdown Calculate(SimulationResult result, int spent, int remaining)
    {
        int before = result.Before.Crashed;
        int after = result.After.Crashed;

        var s = new ScoreBreakdown
        {
            Saved = Mathf.Max(0, before - after),
            Reduction = before > 0 ? Mathf.Clamp01((before - after) / (float)before) : 1f,
            Spent = spent,
            Remaining = remaining
        };

        s.Score = Mathf.Max(0, s.Saved * PointsPerSavedBird - spent * PenaltyPerSpentPoint + remaining * BonusPerRemainingPoint);
        foreach (float t in StarThresholds)
            if (s.Reduction >= t) s.Stars++;
        return s;
    }
}
