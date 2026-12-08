using Sdcb.FFmpeg.Codecs;
using Sdcb.FFmpeg.Raw;
using Watch264.Infrastructure.Export;

namespace Watch264.Tests.Infrastructure;

public sealed class Mp4ExporterTimestampTests
{
    private static readonly AVRational InputTimeBase = new(1, 1000);
    private static readonly AVRational OutputTimeBase = new(1, Mp4Exporter.MuxTimeBase);

    [Fact]
    public void NormalizePacketTimestamps_SynthesizesTimestampsWhenBothMissing()
    {
        using var packet = new Packet
        {
            Dts = ffmpeg.AV_NOPTS_VALUE,
            Pts = ffmpeg.AV_NOPTS_VALUE,
            Duration = 0
        };

        long lastDts = long.MinValue;
        Mp4Exporter.NormalizePacketTimestamps(packet, InputTimeBase, OutputTimeBase, frameDurationTicks: 3000, packetIndex: 4, ref lastDts);

        Assert.Equal(12000, packet.Dts);
        Assert.Equal(12000, packet.Pts);
        Assert.Equal(3000, packet.Duration);
        Assert.Equal(12000, lastDts);
    }

    [Fact]
    public void NormalizePacketTimestamps_CopiesMissingDtsOrPtsAndRescales()
    {
        using var missingDts = new Packet
        {
            Dts = ffmpeg.AV_NOPTS_VALUE,
            Pts = 100, // 100ms in 1/1000 => 9000 in 1/90000
            Duration = 40
        };

        long lastDts = long.MinValue;
        Mp4Exporter.NormalizePacketTimestamps(missingDts, InputTimeBase, OutputTimeBase, frameDurationTicks: 3600, packetIndex: 0, ref lastDts);

        Assert.Equal(9000, missingDts.Dts);
        Assert.Equal(9000, missingDts.Pts);
        Assert.Equal(3600, missingDts.Duration);

        using var missingPts = new Packet
        {
            Dts = 200,
            Pts = ffmpeg.AV_NOPTS_VALUE,
            Duration = 0
        };

        Mp4Exporter.NormalizePacketTimestamps(missingPts, InputTimeBase, OutputTimeBase, frameDurationTicks: 3600, packetIndex: 1, ref lastDts);

        Assert.Equal(18000, missingPts.Dts);
        Assert.Equal(18000, missingPts.Pts);
        Assert.Equal(3600, missingPts.Duration);
    }

    [Fact]
    public void NormalizePacketTimestamps_EnforcesMonotonicDtsAndPtsNotBeforeDts()
    {
        using var packet = new Packet
        {
            Dts = 10, // rescales to 900, which is <= lastDts (5000)
            Pts = 5,  // rescales to 450, which is < clamped Dts (5001)
            Duration = -1
        };

        long lastDts = 5000;
        Mp4Exporter.NormalizePacketTimestamps(packet, InputTimeBase, OutputTimeBase, frameDurationTicks: 3000, packetIndex: 2, ref lastDts);

        Assert.Equal(5001, packet.Dts);
        Assert.Equal(5001, packet.Pts);
        Assert.Equal(5001, lastDts);
        Assert.Equal(3000, packet.Duration);
    }
}
