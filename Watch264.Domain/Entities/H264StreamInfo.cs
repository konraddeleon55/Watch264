namespace Watch264.Domain.Entities;

public sealed class H264StreamInfo
{
    public required string FilePath { get; init; }
    public required string FileName { get; init; }
    public long FileSizeBytes { get; init; }
    public H264SpsInfo? Sps { get; init; }
    public IReadOnlyList<byte[]> SpsList { get; init; } = [];
    public IReadOnlyList<byte[]> PpsList { get; init; } = [];
    public IReadOnlyList<H264AccessUnit> AccessUnits { get; init; } = [];
    public IReadOnlyList<int> KeyframeIndices { get; init; } = [];
    public double DetectedFps { get; init; } = 30.0;
    public bool HasDetectedFps { get; init; }
    public double AverageGopLength { get; init; }

    public double EstimatedBitrateBps(double fps)
    {
        if (AccessUnits.Count == 0 || fps <= 0)
        {
            return 0;
        }

        double durationSeconds = AccessUnits.Count / fps;
        return durationSeconds > 0 ? (FileSizeBytes * 8.0) / durationSeconds : 0;
    }
}
