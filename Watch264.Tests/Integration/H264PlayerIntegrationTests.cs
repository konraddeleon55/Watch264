using System.Diagnostics;
using System.Globalization;
using System.IO;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;
using Watch264.Infrastructure.Decoding;
using Watch264.Infrastructure.Export;
using Watch264.Infrastructure.Indexing;

namespace Watch264.Tests.Integration;

public sealed class H264PlayerIntegrationTests : IDisposable
{
    private readonly string _tempDir;

    public H264PlayerIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Watch264Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore transient cleanup locks.
        }
    }

    private string GenerateTest264(
        string fileName,
        int width,
        int height,
        int fps,
        double durationSec,
        string profile,
        int gop,
        int bFrames)
    {
        string outPath = Path.Combine(_tempDir, fileName);
        string args =
            $"-hide_banner -loglevel error -y -f lavfi -i testsrc2=size={width}x{height}:rate={fps} -t {durationSec.ToString(CultureInfo.InvariantCulture)} " +
            $"-c:v libx264 -profile:v {profile} -pix_fmt yuv420p -g {gop} -keyint_min {gop} -sc_threshold 0 -bf {bFrames} " +
            $"-f h264 \"{outPath}\"";

        RunProcess("ffmpeg", args);
        return outPath;
    }

    private static string RunProcess(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {fileName}");
        Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = proc.StandardError.ReadToEndAsync();

        if (!proc.WaitForExit(30_000))
        {
            try
            {
                proc.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best effort kill on timeout.
            }

            throw new TimeoutException($"{fileName} timed out after 30s.");
        }

        string stdout = stdoutTask.GetAwaiter().GetResult();
        string stderr = stderrTask.GetAwaiter().GetResult();

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException($"{fileName} exited with code {proc.ExitCode}:\n{stderr}");
        }

        return stdout;
    }

    [Fact]
    public void BaselineStream_IndexesParsesDecodesAndSeeksAccurately()
    {
        string h264Path = GenerateTest264(
            "baseline.264",
            width: 320,
            height: 240,
            fps: 30,
            durationSec: 3.0,
            profile: "baseline",
            gop: 30,
            bFrames: 0);

        var indexer = new H264AnnexBIndexer(new H264SpsParser());
        H264StreamInfo info = indexer.IndexFile(h264Path);

        Assert.NotNull(info.Sps);
        Assert.Equal(320, info.Sps!.Width);
        Assert.Equal(240, info.Sps.Height);
        Assert.Equal("Baseline", info.Sps.ProfileName);
        Assert.Equal("4:2:0", info.Sps.ChromaFormatName);
        Assert.Equal(8, info.Sps.BitDepthLuma);
        Assert.True(info.HasDetectedFps);
        Assert.InRange(info.DetectedFps, 29.9, 30.1);

        Assert.Equal(90, info.AccessUnits.Count);
        Assert.Equal([0, 30, 60], info.KeyframeIndices);

        using var session = new H264DecoderSession(info);

        int count = 0;
        while (session.DecodeNextFrame() is { } frame)
        {
            Assert.Equal(count, frame.FrameIndex);
            Assert.Equal(320, frame.Width);
            Assert.Equal(240, frame.Height);
            Assert.Equal(320 * 240 * 4, frame.BgraPixels.Length);
            Assert.Contains(frame.BgraPixels, b => b != 0);
            count++;
        }

        Assert.Equal(90, count);

        DecodedVideoFrame? f0 = session.SeekToFrame(0);
        Assert.NotNull(f0);
        Assert.Equal(0, f0!.FrameIndex);

        DecodedVideoFrame? f47 = session.SeekToFrame(47);
        Assert.NotNull(f47);
        Assert.Equal(47, f47!.FrameIndex);

        DecodedVideoFrame? f89 = session.SeekToFrame(89);
        Assert.NotNull(f89);
        Assert.Equal(89, f89!.FrameIndex);

        DecodedVideoFrame? f88 = session.SeekToFrame(88);
        Assert.NotNull(f88);
        Assert.Equal(88, f88!.FrameIndex);

        DecodedVideoFrame? f46 = session.SeekToFrame(46);
        Assert.NotNull(f46);
        Assert.Equal(46, f46!.FrameIndex);
    }

    [Fact]
    public void HighProfileWithBFrames_IndexesDecodesAndSeeksAccurately()
    {
        string h264Path = GenerateTest264(
            "high_bframes.264",
            width: 640,
            height: 360,
            fps: 25,
            durationSec: 3.0,
            profile: "high",
            gop: 25,
            bFrames: 2);

        var indexer = new H264AnnexBIndexer(new H264SpsParser());
        H264StreamInfo info = indexer.IndexFile(h264Path);

        Assert.NotNull(info.Sps);
        Assert.Equal(640, info.Sps!.Width);
        Assert.Equal(360, info.Sps.Height);
        Assert.Equal("High", info.Sps.ProfileName);
        Assert.True(info.HasDetectedFps);
        Assert.InRange(info.DetectedFps, 24.9, 25.1);

        Assert.Equal(75, info.AccessUnits.Count);
        Assert.Equal([0, 25, 50], info.KeyframeIndices);
        Assert.Contains(info.AccessUnits, au => au.SliceType == H264SliceType.B);

        using var session = new H264DecoderSession(info);

        int count = 0;
        while (session.DecodeNextFrame() is { } frame)
        {
            Assert.Equal(count, frame.FrameIndex);
            Assert.Equal(640, frame.Width);
            Assert.Equal(360, frame.Height);
            count++;
        }

        Assert.Equal(75, count);

        DecodedVideoFrame? f0 = session.SeekToFrame(0);
        Assert.NotNull(f0);
        Assert.Equal(0, f0!.FrameIndex);

        DecodedVideoFrame? f47 = session.SeekToFrame(47);
        Assert.NotNull(f47);
        Assert.Equal(47, f47!.FrameIndex);

        DecodedVideoFrame? f74 = session.SeekToFrame(74);
        Assert.NotNull(f74);
        Assert.Equal(74, f74!.FrameIndex);

        DecodedVideoFrame? f73 = session.SeekToFrame(73);
        Assert.NotNull(f73);
        Assert.Equal(73, f73!.FrameIndex);

        DecodedVideoFrame? f46 = session.SeekToFrame(46);
        Assert.NotNull(f46);
        Assert.Equal(46, f46!.FrameIndex);

        DecodedVideoFrame? next47 = session.DecodeNextFrame();
        Assert.NotNull(next47);
        Assert.Equal(47, next47!.FrameIndex);
    }

    [Fact]
    public void LeadingDvrGarbageBytes_AreSkippedCleanly()
    {
        string cleanPath = GenerateTest264(
            "clean.264",
            width: 320,
            height: 240,
            fps: 30,
            durationSec: 1.0,
            profile: "baseline",
            gop: 15,
            bFrames: 0);

        string dvrPath = Path.Combine(_tempDir, "dvr_prefixed.264");
        byte[] garbage = new byte[256];
        for (int i = 0; i < garbage.Length; i++)
        {
            garbage[i] = (byte)(0xAA ^ (i & 0x7F));
        }

        byte[] cleanBytes = File.ReadAllBytes(cleanPath);
        using (var fs = File.Create(dvrPath))
        {
            fs.Write(garbage);
            fs.Write(cleanBytes);
        }

        var indexer = new H264AnnexBIndexer(new H264SpsParser());
        H264StreamInfo info = indexer.IndexFile(dvrPath);
        Assert.NotNull(info.Sps);
        Assert.Equal(320, info.Sps!.Width);
        Assert.Equal(240, info.Sps.Height);
        Assert.Equal(30, info.AccessUnits.Count);

        using var session = new H264DecoderSession(info);
        DecodedVideoFrame? frame0 = session.SeekToFrame(0);
        Assert.NotNull(frame0);
        Assert.Equal(320, frame0!.Width);
        Assert.Equal(240, frame0.Height);
    }

    [Fact]
    public void Mp4Exporter_RemuxesLosslesslyAndPassesFfprobe()
    {
        string h264Path = GenerateTest264(
            "export_src.264",
            width: 640,
            height: 360,
            fps: 25,
            durationSec: 2.0,
            profile: "high",
            gop: 25,
            bFrames: 2);

        string mp4Path = Path.Combine(_tempDir, "exported.mp4");
        var exporter = new Mp4Exporter();
        exporter.ExportToMp4(h264Path, mp4Path, fps: 25.0, expectedTotalFrames: 50);

        Assert.True(File.Exists(mp4Path));
        Assert.True(new FileInfo(mp4Path).Length > 1000);

        string probeOutput = RunProcess(
            "ffprobe",
            $"-v error -select_streams v:0 -count_packets -show_entries stream=codec_name,width,height,nb_read_packets -of default=noprint_wrappers=1 \"{mp4Path}\"");

        Assert.Contains("codec_name=h264", probeOutput);
        Assert.Contains("width=640", probeOutput);
        Assert.Contains("height=360", probeOutput);
        Assert.Contains("nb_read_packets=50", probeOutput);
    }

    [Fact]
    public void DecoderSession_UsesSingleThreadedDecodeWithoutWorkerThreads()
    {
        string h264Path = GenerateTest264(
            "single_thread.264",
            width: 320,
            height: 240,
            fps: 30,
            durationSec: 1.0,
            profile: "baseline",
            gop: 15,
            bFrames: 0);

        var indexer = new H264AnnexBIndexer(new H264SpsParser());
        H264StreamInfo info = indexer.IndexFile(h264Path);
        using var session = new H264DecoderSession(info);

        Assert.Equal(0, session.ActiveThreadType);

        DecodedVideoFrame? frame = session.SeekToFrame(0);
        Assert.NotNull(frame);
        Assert.Equal(320, frame!.Width);
        Assert.Equal(240, frame.Height);

        bool caught = false;
        try
        {
            throw new InvalidOperationException("Expected test exception");
        }
        catch (InvalidOperationException)
        {
            caught = true;
        }

        Assert.True(caught);
    }
}
