using Sdcb.FFmpeg.Raw;
using Sdcb.FFmpeg.Swscales;
using Sdcb.FFmpeg.Utils;
using Watch264.Domain.Entities;

namespace Watch264.Infrastructure.Decoding;

internal sealed unsafe class BgraFrameConverter : IDisposable
{
    private readonly VideoFrameConverter _converter = new();
    private readonly FrameBufferPool _bufferPool = new();
    private Frame? _bgraFrame;
    private int _bgraWidth;
    private int _bgraHeight;
    private bool _disposed;

    public DecodedVideoFrame Convert(Frame rawFrame, int frameIndex)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int width = rawFrame.Width;
        int height = rawFrame.Height;
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("Decoded frame has invalid dimensions.");
        }

        if (_bgraFrame is null || _bgraWidth != width || _bgraHeight != height)
        {
            _bgraFrame?.Dispose();
            _bgraFrame = Frame.CreateVideo(width, height, AVPixelFormat.Bgra);
            _bgraFrame.EnsureBuffer(32);
            _bgraWidth = width;
            _bgraHeight = height;
        }

        _converter.ConvertFrame(rawFrame, _bgraFrame);

        int dstStride = width * 4;
        byte[] pixels = _bufferPool.Rent(dstStride * height);

        byte* srcBase = (byte*)_bgraFrame.Data[0];
        int srcStride = _bgraFrame.Linesize[0];
        if (srcBase == null || srcStride <= 0)
        {
            _bufferPool.Return(pixels);
            throw new InvalidOperationException("Invalid BGRA frame buffer.");
        }

        fixed (byte* dstBase = pixels)
        {
            FrameBufferCopier.CopyRows(srcBase, srcStride, dstBase, dstStride, height);
        }

        AVPixelFormat srcFmt = (AVPixelFormat)rawFrame.Format;
        string pictureType = rawFrame.PictType switch
        {
            AVPictureType.I => "I",
            AVPictureType.P => "P",
            AVPictureType.B => "B",
            AVPictureType.S => "S",
            AVPictureType.Si => "SI",
            AVPictureType.Sp => "SP",
            AVPictureType.Bi => "BI",
            _ => "?"
        };

        return new DecodedVideoFrame
        {
            FrameIndex = frameIndex,
            Width = width,
            Height = height,
            Stride = dstStride,
            BgraPixels = pixels,
            PixelFormatName = srcFmt.ToString(),
            PictureType = pictureType,
            BufferReleaser = _bufferPool.ReturnAction
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _bgraFrame?.Dispose();
        _bgraFrame = null;
        _converter.Dispose();
        _bufferPool.Dispose();
    }
}
