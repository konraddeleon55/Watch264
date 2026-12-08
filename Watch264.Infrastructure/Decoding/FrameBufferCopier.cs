namespace Watch264.Infrastructure.Decoding;

/// <summary>
/// High-throughput 2D pixel buffer copier using contiguous memcpy and parallel
/// horizontal bands for large video frames.
/// </summary>
public static unsafe class FrameBufferCopier
{
    internal const int ParallelByteThreshold = 12 * 1024 * 1024; // 12 MB (1080p uses single contiguous memcpy; 1440p/4K uses parallel bands)
    private const int MaxBands = 8;

    public static void CopyRows(
        ReadOnlySpan<byte> src,
        int srcStride,
        Span<byte> dst,
        int dstStride,
        int height)
    {
        if (height <= 0 || srcStride <= 0 || dstStride <= 0)
        {
            return;
        }

        if ((long)srcStride * height > src.Length || (long)dstStride * height > dst.Length)
        {
            throw new ArgumentException("Source or destination buffer is smaller than stride * height.");
        }

        fixed (byte* srcBase = src)
        fixed (byte* dstBase = dst)
        {
            CopyRows(srcBase, srcStride, dstBase, dstStride, height);
        }
    }

    public static void CopyRows(
        byte* srcBase,
        int srcStride,
        byte* dstBase,
        int dstStride,
        int height)
    {
        if (srcBase == null || dstBase == null || height <= 0 || srcStride <= 0 || dstStride <= 0)
        {
            return;
        }

        int copyBytesPerRow = Math.Min(srcStride, dstStride);
        long totalCopyBytes = (long)copyBytesPerRow * height;

        if (totalCopyBytes >= ParallelByteThreshold && Environment.ProcessorCount > 1 && height >= 64)
        {
            int bands = Math.Min(Math.Min(Environment.ProcessorCount, MaxBands), height);
            int rowsPerBand = (height + bands - 1) / bands;
            nint srcPtr = (nint)srcBase;
            nint dstPtr = (nint)dstBase;

            Parallel.For(0, bands, band =>
            {
                int yStart = band * rowsPerBand;
                int yEnd = Math.Min(height, yStart + rowsPerBand);
                if (yStart < yEnd)
                {
                    CopyBand((byte*)srcPtr, srcStride, (byte*)dstPtr, dstStride, yStart, yEnd, copyBytesPerRow);
                }
            });
            return;
        }

        CopyBand(srcBase, srcStride, dstBase, dstStride, 0, height, copyBytesPerRow);
    }

    private static void CopyBand(
        byte* srcBase,
        int srcStride,
        byte* dstBase,
        int dstStride,
        int yStart,
        int yEnd,
        int copyBytesPerRow)
    {
        if (srcStride == dstStride && copyBytesPerRow == dstStride)
        {
            long byteOffset = (long)yStart * dstStride;
            long totalBytes = (long)(yEnd - yStart) * dstStride;
            Buffer.MemoryCopy(srcBase + byteOffset, dstBase + byteOffset, totalBytes, totalBytes);
            return;
        }

        for (int y = yStart; y < yEnd; y++)
        {
            Buffer.MemoryCopy(
                srcBase + ((long)y * srcStride),
                dstBase + ((long)y * dstStride),
                dstStride,
                copyBytesPerRow);
        }
    }
}
