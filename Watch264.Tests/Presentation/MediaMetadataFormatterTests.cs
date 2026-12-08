using Watch264.Domain.Entities;
using Watch264.Presentation.Formatting;

namespace Watch264.Tests.Presentation;

public sealed class MediaMetadataFormatterTests
{
    [Theory]
    [InlineData(0, 30.0, 0.0)]
    [InlineData(60, 30.0, 2.0)]
    [InlineData(25, 25.0, 1.0)]
    [InlineData(-5, 30.0, 0.0)]
    [InlineData(10, 0.0, 0.0)]
    [InlineData(10, -24.0, 0.0)]
    [InlineData(10, double.NaN, 0.0)]
    [InlineData(10, double.PositiveInfinity, 0.0)]
    public void FrameToSeconds_ComputesExpectedDuration(int frameIndex, double fps, double expected)
    {
        Assert.Equal(expected, MediaMetadataFormatter.FrameToSeconds(frameIndex, fps), precision: 6);
    }

    [Theory]
    [InlineData(-1.0, "00:00.000")]
    [InlineData(double.NaN, "00:00.000")]
    [InlineData(65.25, "01:05.250")]
    [InlineData(3661.5, "01:01:01.500")]
    public void FormatTimecode_FormatsExpectedOutput(double seconds, string expected)
    {
        Assert.Equal(expected, MediaMetadataFormatter.FormatTimecode(seconds));
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void FormatBytes_FormatsExpectedOutput(long bytes, string expected)
    {
        Assert.Equal(expected, MediaMetadataFormatter.FormatBytes(bytes));
    }

    [Theory]
    [InlineData(0, "—")]
    [InlineData(500_000, "500.0 kbps")]
    [InlineData(2_500_000, "2.50 Mbps")]
    public void FormatBitrate_FormatsExpectedOutput(double bps, string expected)
    {
        Assert.Equal(expected, MediaMetadataFormatter.FormatBitrate(bps));
    }

    [Fact]
    public void ResolveFrameBadgeLabel_PrioritizesKeyframeThenSliceTypeThenFallback()
    {
        var info = new H264StreamInfo
        {
            FilePath = "a.264",
            FileName = "a.264",
            AccessUnits =
            [
                new H264AccessUnit(0, 0, 10, IsKeyframe: true, H264SliceType.I, 0, 0),
                new H264AccessUnit(1, 10, 10, IsKeyframe: false, H264SliceType.B, 0, 0),
                new H264AccessUnit(2, 20, 10, IsKeyframe: false, H264SliceType.Unknown, 0, 0)
            ]
        };

        Assert.Equal("IDR", MediaMetadataFormatter.ResolveFrameBadgeLabel(info, 0, "P"));
        Assert.Equal("B", MediaMetadataFormatter.ResolveFrameBadgeLabel(info, 1, null));
        Assert.Equal("P", MediaMetadataFormatter.ResolveFrameBadgeLabel(info, 2, "P"));
        Assert.Equal("?", MediaMetadataFormatter.ResolveFrameBadgeLabel(info, 2, null));
    }
}
