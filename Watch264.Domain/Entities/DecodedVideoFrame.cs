namespace Watch264.Domain.Entities;

public sealed class DecodedVideoFrame
{
    private Action<byte[]>? _releaseBuffer;

    public required int FrameIndex { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int Stride { get; init; }
    public required byte[] BgraPixels { get; init; }
    public required string PixelFormatName { get; init; }
    public required string PictureType { get; init; }

    public Action<byte[]>? BufferReleaser
    {
        init => _releaseBuffer = value;
    }

    /// <summary>
    /// Returns the underlying pixel buffer to its pool (if pooled). Safe to call multiple times.
    /// </summary>
    public void ReleaseBuffer()
    {
        Action<byte[]>? release = Interlocked.Exchange(ref _releaseBuffer, null);
        release?.Invoke(BgraPixels);
    }
}
