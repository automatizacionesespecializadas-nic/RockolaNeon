namespace RockolaNeon.Services;

public enum TrialState
{
    Active,
    Expired,
    ClockRollback
}

public sealed record TrialEvaluation(
    TrialState State,
    DateTimeOffset FirstRunUtc,
    DateTimeOffset ExpiresUtc,
    DateTimeOffset LastSeenUtc,
    TimeSpan Remaining)
{
    public bool AllowsPlayback => State == TrialState.Active;
    public const int DurationHours = 72;
}

public static class LicenseTrialPolicy
{
    public static TrialEvaluation Evaluate(
        DateTimeOffset firstRunUtc,
        DateTimeOffset lastSeenUtc,
        DateTimeOffset nowUtc)
    {
        firstRunUtc = firstRunUtc.ToUniversalTime();
        lastSeenUtc = lastSeenUtc.ToUniversalTime();
        nowUtc = nowUtc.ToUniversalTime();

        var expiresUtc = firstRunUtc.AddHours(TrialEvaluation.DurationHours);
        if (nowUtc < lastSeenUtc.AddMinutes(-2))
        {
            return new TrialEvaluation(
                TrialState.ClockRollback,
                firstRunUtc,
                expiresUtc,
                lastSeenUtc,
                TimeSpan.Zero);
        }

        var remaining = expiresUtc - nowUtc;
        return new TrialEvaluation(
            remaining > TimeSpan.Zero ? TrialState.Active : TrialState.Expired,
            firstRunUtc,
            expiresUtc,
            lastSeenUtc,
            remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
    }
}
