using Watch264.Domain.Entities;
using Watch264.Infrastructure.Decoding;

namespace Watch264.Tests.Infrastructure;

public sealed class FrameBufferPoolTests
{
    [Fact]
    public void RentAndReturn_ReusesExactSizedBufferAndIsIdempotentOnRelease()
    {
        using var pool = new FrameBufferPool(maxRetainedBuffers: 4);

        byte[] first = pool.Rent(1024);
        Assert.Equal(1024, first.Length);

        var frame = new DecodedVideoFrame
        {
            FrameIndex = 0,
            Width = 16,
            Height = 16,
            Stride = 64,
            BgraPixels = first,
            PixelFormatName = "Yuv420p",
            PictureType = "I",
            BufferReleaser = pool.ReturnAction
        };

        // Releasing twice must return the buffer only once.
        frame.ReleaseBuffer();
        frame.ReleaseBuffer();

        byte[] reused = pool.Rent(1024);
        Assert.Same(first, reused);

        // Pool should now be empty, so a second rent allocates a distinct buffer.
        byte[] second = pool.Rent(1024);
        Assert.NotSame(first, second);
        Assert.Equal(1024, second.Length);
    }

    [Fact]
    public void Rent_DifferentSize_DropsStaleBuffersAndReturnsNewExactLength()
    {
        using var pool = new FrameBufferPool(maxRetainedBuffers: 4);

        byte[] small = pool.Rent(256);
        pool.Return(small);

        byte[] large = pool.Rent(1024);
        Assert.Equal(1024, large.Length);

        // Returning the stale smaller buffer must be ignored.
        pool.Return(small);
        byte[] anotherLarge = pool.Rent(1024);
        Assert.NotSame(small, anotherLarge);
        Assert.Equal(1024, anotherLarge.Length);
    }
}
