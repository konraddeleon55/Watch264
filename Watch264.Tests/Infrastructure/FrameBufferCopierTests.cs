using Watch264.Infrastructure.Decoding;

namespace Watch264.Tests.Infrastructure;

public sealed class FrameBufferCopierTests
{
    [Theory]
    [InlineData(64, 32, 0, 0)]      // Small frame, same stride (sequential contiguous path)
    [InlineData(64, 32, 16, 0)]     // Small frame, padded src stride (sequential row path)
    [InlineData(64, 32, 0, 24)]     // Small frame, padded dst stride
    [InlineData(1920, 1080, 0, 0)]  // 1080p, same stride (single contiguous memcpy)
    [InlineData(1920, 1080, 64, 0)] // 1080p, padded src stride (sequential row path)
    [InlineData(3840, 2160, 0, 0)]  // 4K (>12 MB), same stride (parallel contiguous bands)
    [InlineData(3840, 2160, 64, 0)] // 4K (>12 MB), padded src stride (parallel row bands)
    [InlineData(3840, 2160, 0, 32)] // 4K (>12 MB), padded dst stride (parallel row bands)
    public void CopyRows_CopiesExactPixelsAcrossSequentialAndParallelPaths(
        int width,
        int height,
        int srcPadBytes,
        int dstPadBytes)
    {
        int rowBytes = width * 4;
        int srcStride = rowBytes + srcPadBytes;
        int dstStride = rowBytes + dstPadBytes;

        byte[] src = new byte[srcStride * height];
        byte[] dst = new byte[dstStride * height];

        // Fill identifiable pattern per row & column
        for (int y = 0; y < height; y++)
        {
            int rowStart = y * srcStride;
            src[rowStart] = (byte)(y & 0xFF);
            src[rowStart + 1] = (byte)((y >> 8) & 0xFF);
            src[rowStart + rowBytes - 1] = (byte)((y * 31) & 0xFF);
        }

        FrameBufferCopier.CopyRows(src, srcStride, dst, dstStride, height);

        int copyBytes = Math.Min(srcStride, dstStride);
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> expected = src.AsSpan(y * srcStride, copyBytes);
            ReadOnlySpan<byte> actual = dst.AsSpan(y * dstStride, copyBytes);
            Assert.True(expected.SequenceEqual(actual), $"Row {y} mismatch.");
        }
    }
}
