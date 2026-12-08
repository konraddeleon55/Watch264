using System.IO;
using Watch264.Application.Abstractions;
using Watch264.Application.Playback;
using Watch264.Domain.Entities;

namespace Watch264.Tests.Application;

public sealed class MediaPlayerControllerTests
{
    private sealed class FakeIndexer(H264StreamInfo streamInfo) : IH264StreamIndexer
    {
        public H264StreamInfo IndexFile(
            string filePath,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default)
        {
            progress?.Report(1.0);
            return streamInfo;
        }
    }

    private sealed class FakeDecoderSessionFactory(FakeDecoderSession session) : IH264DecoderSessionFactory
    {
        public IH264DecoderSession Create(H264StreamInfo streamInfo) => session;
    }

    private sealed class FakeDecoderSession(H264StreamInfo streamInfo) : IH264DecoderSession
    {
        private int _cursor;
        public bool IsDisposed { get; private set; }

        public H264StreamInfo StreamInfo => streamInfo;
        public int ActiveThreadType => 0;

        public DecodedVideoFrame? DecodeNextFrame()
        {
            if (_cursor >= streamInfo.AccessUnits.Count)
            {
                return null;
            }

            return MakeFrame(_cursor++);
        }

        public DecodedVideoFrame? SeekToFrame(int targetFrameIndex)
        {
            int clamped = Math.Clamp(targetFrameIndex, 0, streamInfo.AccessUnits.Count - 1);
            _cursor = clamped + 1;
            return MakeFrame(clamped);
        }

        public void Dispose() => IsDisposed = true;

        private static DecodedVideoFrame MakeFrame(int index) => new()
        {
            FrameIndex = index,
            Width = 16,
            Height = 16,
            Stride = 64,
            BgraPixels = new byte[16 * 64],
            PixelFormatName = "Yuv420p",
            PictureType = index % 10 == 0 ? "I" : "P"
        };
    }

    private static H264StreamInfo CreateSampleStream(int frameCount = 30)
    {
        var aus = new List<H264AccessUnit>(frameCount);
        var kfs = new List<int>();
        for (int i = 0; i < frameCount; i++)
        {
            bool kf = i % 10 == 0;
            if (kf)
            {
                kfs.Add(i);
            }

            aus.Add(new H264AccessUnit(i, i * 100L, 100, kf, kf ? H264SliceType.I : H264SliceType.P, 0, 0));
        }

        return new H264StreamInfo
        {
            FilePath = "sample.264",
            FileName = "sample.264",
            FileSizeBytes = frameCount * 100L,
            AccessUnits = aus,
            KeyframeIndices = kfs,
            DetectedFps = 25.0,
            HasDetectedFps = true,
            AverageGopLength = 10.0
        };
    }

    [Fact]
    public async Task LoadAsync_EmitsStreamLoadedAndFirstFrame()
    {
        H264StreamInfo stream = CreateSampleStream(20);
        var session = new FakeDecoderSession(stream);
        using var controller = new MediaPlayerController(
            new FakeIndexer(stream),
            new FakeDecoderSessionFactory(session));

        H264StreamInfo? loaded = null;
        DecodedVideoFrame? firstFrame = null;
        controller.StreamLoaded += s => loaded = s;
        controller.FrameReady += f => firstFrame ??= f;

        H264StreamInfo result = await controller.LoadAsync("sample.264");

        Assert.Same(stream, result);
        Assert.Same(stream, loaded);
        Assert.NotNull(firstFrame);
        Assert.Equal(0, firstFrame!.FrameIndex);
        Assert.Equal(PlaybackState.Playing, controller.State);
        Assert.Equal(20, controller.TotalFrames);
        Assert.Equal(25.0, controller.EffectiveFps);
    }

    [Fact]
    public async Task EmptyStream_ThrowsInvalidDataExceptionAndResetsStateToEmpty()
    {
        H264StreamInfo emptyStream = CreateSampleStream(0);
        var session = new FakeDecoderSession(emptyStream);
        using var controller = new MediaPlayerController(
            new FakeIndexer(emptyStream),
            new FakeDecoderSessionFactory(session));

        await Assert.ThrowsAsync<InvalidDataException>(() => controller.LoadAsync("empty.264"));
        Assert.Equal(PlaybackState.Empty, controller.State);
    }

    [Fact]
    public async Task SeekStepAndKeyframeJump_UpdateCurrentFrameIndexCorrectly()
    {
        H264StreamInfo stream = CreateSampleStream(30);
        var session = new FakeDecoderSession(stream);
        using var controller = new MediaPlayerController(
            new FakeIndexer(stream),
            new FakeDecoderSessionFactory(session));

        await controller.LoadAsync("sample.264");
        controller.Pause();

        var frameGate = new ManualResetEventSlim(false);
        int latestIndex = -1;
        controller.FrameReady += f =>
        {
            latestIndex = f.FrameIndex;
            frameGate.Set();
        };

        frameGate.Reset();
        controller.SeekToFrame(15);
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(15, latestIndex);
        Assert.Equal(15, controller.CurrentFrameIndex);

        frameGate.Reset();
        controller.StepForward();
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(16, latestIndex);

        frameGate.Reset();
        controller.StepBackward();
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(15, latestIndex);

        frameGate.Reset();
        controller.JumpToNextKeyframe();
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(20, latestIndex);

        frameGate.Reset();
        controller.JumpToPreviousKeyframe();
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(10, latestIndex);
    }

    [Fact]
    public async Task ConfigurationMethods_UpdateFpsSpeedLoopAndDisposeCleansUpSession()
    {
        H264StreamInfo stream = CreateSampleStream(10);
        var session = new FakeDecoderSession(stream);
        var controller = new MediaPlayerController(
            new FakeIndexer(stream),
            new FakeDecoderSessionFactory(session));

        await controller.LoadAsync("sample.264");

        controller.SetFpsOverride(60.0);
        Assert.Equal(60.0, controller.EffectiveFps);
        controller.SetFpsOverride(null);
        Assert.Equal(25.0, controller.EffectiveFps);

        controller.SetPlaybackSpeed(50.0);
        Assert.Equal(16.0, controller.PlaybackSpeed);
        controller.SetPlaybackSpeed(0.01);
        Assert.Equal(0.1, controller.PlaybackSpeed);

        controller.SetLoop(true);
        Assert.True(controller.IsLooping);

        controller.Dispose();
        Assert.True(session.IsDisposed);
    }

    [Fact]
    public async Task PrefetchBuffer_PreservesExactFrameOrderAcrossPauseAndStepForward()
    {
        H264StreamInfo stream = CreateSampleStream(30);
        var session = new FakeDecoderSession(stream);
        using var controller = new MediaPlayerController(
            new FakeIndexer(stream),
            new FakeDecoderSessionFactory(session));

        await controller.LoadAsync("sample.264");
        // Allow decoder prefetch worker to pre-buffer ahead while playing.
        await Task.Delay(50);
        controller.Pause();

        var frameGate = new ManualResetEventSlim(false);
        int latestIndex = -1;
        controller.FrameReady += f =>
        {
            latestIndex = f.FrameIndex;
            frameGate.Set();
        };

        int beforeStep = controller.CurrentFrameIndex;
        frameGate.Reset();
        controller.StepForward();
        Assert.True(frameGate.Wait(2000));
        Assert.Equal(beforeStep + 1, latestIndex);
        Assert.Equal(beforeStep + 1, controller.CurrentFrameIndex);
    }
}
