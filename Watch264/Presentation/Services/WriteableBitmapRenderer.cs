using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Watch264.Domain.Entities;
using Watch264.Infrastructure.Decoding;

namespace Watch264.Presentation.Services;

internal sealed unsafe class WriteableBitmapRenderer
{
    private WriteableBitmap? _bitmap;

    public (WriteableBitmap Bitmap, bool SizeChanged) Render(DecodedVideoFrame frame)
    {
        bool sizeChanged = _bitmap is null ||
                           _bitmap.PixelWidth != frame.Width ||
                           _bitmap.PixelHeight != frame.Height;

        if (sizeChanged)
        {
            _bitmap = new WriteableBitmap(
                frame.Width,
                frame.Height,
                96,
                96,
                PixelFormats.Bgra32,
                null);
        }

        _bitmap!.Lock();
        try
        {
            int dstStride = _bitmap.BackBufferStride;
            int srcStride = frame.Stride;
            byte* dstBase = (byte*)_bitmap.BackBuffer;

            fixed (byte* srcBase = frame.BgraPixels)
            {
                FrameBufferCopier.CopyRows(srcBase, srcStride, dstBase, dstStride, frame.Height);
            }

            _bitmap.AddDirtyRect(new Int32Rect(0, 0, frame.Width, frame.Height));
        }
        finally
        {
            _bitmap.Unlock();
        }

        return (_bitmap, sizeChanged);
    }
}
