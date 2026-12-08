namespace Watch264.Domain.Entities;

public sealed class H264SpsInfo
{
    public int ProfileIdc { get; init; }
    public string ProfileName { get; init; } = string.Empty;
    public int LevelIdc { get; init; }
    public string LevelText { get; init; } = string.Empty;
    public int Width { get; init; }
    public int Height { get; init; }
    public int ChromaFormatIdc { get; init; }
    public string ChromaFormatName { get; init; } = "4:2:0";
    public int BitDepthLuma { get; init; } = 8;
    public int BitDepthChroma { get; init; } = 8;
    public bool HasVuiTiming { get; init; }
    public double VuiFps { get; init; }
    public bool FixedFrameRateFlag { get; init; }
}
