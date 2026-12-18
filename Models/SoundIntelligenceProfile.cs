namespace RockolaNeon.Models;

sealed record SoundIntelligenceProfile(
    string FilePath,
    long FileLength,
    long LastWriteUtcTicks,
    long DurationMs,
    double RmsDbfs,
    double PeakDbfs,
    double GainDb,
    float[] EqualizerBands,
    bool NormalizeEnabled,
    bool EqualizerEnabled,
    string AnalyzedAtUtc,
    int AlgorithmVersion);

sealed record SoundAnalysisProgress(
    int Total,
    int Analyzed,
    int Skipped,
    int Failed,
    string CurrentFile,
    TimeSpan EstimatedTotal,
    TimeSpan Elapsed,
    int Remaining);

sealed record SoundAnalysisSummary(
    int Total,
    int Analyzed,
    int Skipped,
    int Failed,
    TimeSpan Elapsed,
    long TotalBytes);
