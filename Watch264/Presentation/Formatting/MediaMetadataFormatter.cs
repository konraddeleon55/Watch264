using Watch264.Domain.Entities;

namespace Watch264.Presentation.Formatting;

public static class MediaMetadataFormatter
{
    public static double FrameToSeconds(int frameIndex, double fps)
    {
        if (frameIndex <= 0 || fps <= 0 || double.IsNaN(fps) || double.IsInfinity(fps))
        {
            return 0;
        }

        return frameIndex / fps;
    }

    public static string FormatTimecode(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
        {
            seconds = 0;
        }

        var ts = TimeSpan.FromSeconds(seconds);
        return ts.TotalHours >= 1.0
            ? $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds:000}"
            : $"{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds:000}";
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        int unitIdx = 0;
        while (value >= 1024.0 && unitIdx < units.Length - 1)
        {
            value /= 1024.0;
            unitIdx++;
        }

        return $"{value:0.##} {units[unitIdx]}";
    }

    public static string FormatBitrate(double bps)
    {
        if (bps <= 0)
        {
            return "—";
        }

        return bps >= 1_000_000
            ? $"{bps / 1_000_000:0.00} Mbps"
            : $"{bps / 1_000:0.0} kbps";
    }

    public static string FormatCodecPill(H264StreamInfo info, double effectiveFps)
    {
        string resText = info.Sps is not null
            ? $"{info.Sps.Width}×{info.Sps.Height} • {info.Sps.ProfileName} {info.Sps.LevelText}"
            : "Raw H.264";
        string fpsText = info.HasDetectedFps
            ? $"{info.DetectedFps:0.##} fps"
            : $"{effectiveFps:0.##} fps (default)";
        return $"{resText} • {fpsText}";
    }

    public static string FormatVuiFps(H264StreamInfo info) =>
        info.HasDetectedFps
            ? $"{info.DetectedFps:0.###} fps{(info.Sps?.FixedFrameRateFlag == true ? " (fixed)" : "")}"
            : "None (using override)";

    public static string ResolveFrameBadgeLabel(H264StreamInfo info, int frameIndex, string? decodedPicType)
    {
        if (frameIndex >= 0 && frameIndex < info.AccessUnits.Count)
        {
            H264AccessUnit au = info.AccessUnits[frameIndex];
            if (au.IsKeyframe)
            {
                return "IDR";
            }

            if (au.SliceType != H264SliceType.Unknown)
            {
                return au.SliceType.ToString();
            }
        }

        return string.IsNullOrEmpty(decodedPicType) ? "?" : decodedPicType;
    }
}
