using Watch264.Application.Playback;
using Watch264.Domain.Entities;

namespace Watch264.Tests.Application;

public sealed class FrameLookaheadBufferTests
{
    private static DecodedVideoFrame CreateFrame(int index, Action onRelease) => new()
    {
        FrameIndex = index,
        Width = 4,
        Height = 4,
        Stride = 16,
        BgraPixels = new byte[64],
        PixelFormatName = "Yuv420p",
        PictureType = "P",
        BufferReleaser = _ => onRelease()
    };

    [Fact]
    public void EnqueueDequeueAndFlush_MaintainsOrderAndReleasesFlushedBuffers()
    {
        var buffer = new FrameLookaheadBuffer(capacity: 2);
        long gen = buffer.Generation;
        int releasedCount = 0;

        Assert.True(buffer.TryEnqueue(CreateFrame(1, () => releasedCount++), gen));
        Assert.True(buffer.TryEnqueue(CreateFrame(2, () => releasedCount++), gen));
        Assert.False(buffer.NeedsPrefetch);

        // Enqueue beyond capacity fails and releases the rejected frame immediately.
        Assert.False(buffer.TryEnqueue(CreateFrame(3, () => releasedCount++), gen));
        Assert.Equal(1, releasedCount);

        Assert.True(buffer.TryDequeue(out DecodedVideoFrame? f1, out bool eof));
        Assert.False(eof);
        Assert.Equal(1, f1!.FrameIndex);
        Assert.True(buffer.NeedsPrefetch);

        // Flush releases remaining buffered frame (#2) and advances generation.
        long newGen = buffer.Flush();
        Assert.Equal(gen + 1, newGen);
        Assert.Equal(2, releasedCount);
        Assert.Equal(0, buffer.Count);

        // Enqueue with stale generation is rejected and released immediately.
        Assert.False(buffer.TryEnqueue(CreateFrame(4, () => releasedCount++), gen));
        Assert.Equal(3, releasedCount);
    }

    [Fact]
    public void EndOfStream_SignaledOnlyAfterBufferedFramesDrain()
    {
        var buffer = new FrameLookaheadBuffer(capacity: 4);
        long gen = buffer.Generation;

        Assert.True(buffer.TryEnqueue(CreateFrame(10, () => { }), gen));
        buffer.MarkEndOfStream(gen);

        Assert.False(buffer.NeedsPrefetch);
        Assert.True(buffer.HasFrameOrEndOfStream(out bool hasFrame, out bool isEof));
        Assert.True(hasFrame);
        Assert.False(isEof);

        Assert.True(buffer.TryDequeue(out DecodedVideoFrame? frame, out bool eof));
        Assert.Equal(10, frame!.FrameIndex);
        Assert.False(eof);

        Assert.True(buffer.HasFrameOrEndOfStream(out hasFrame, out isEof));
        Assert.False(hasFrame);
        Assert.True(isEof);

        buffer.ClearEndOfStream();
        Assert.True(buffer.NeedsPrefetch);
    }
}
