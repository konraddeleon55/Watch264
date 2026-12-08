using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;

namespace Watch264.Presentation.Services;

public sealed class PngSnapshotService : IFrameSnapshotService
{
    public void SavePng(DecodedVideoFrame frame, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        BitmapSource source = BitmapSource.Create(
            frame.Width,
            frame.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            frame.BgraPixels,
            frame.Stride);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using FileStream fs = File.Create(outputPath);
        encoder.Save(fs);
    }
}
