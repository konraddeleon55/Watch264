using Watch264.Domain.Entities;

namespace Watch264.Application.Abstractions;

public interface IPlaybackController : IPlaybackTransport, IPlaybackConfiguration, IDisposable
{
    event Action<DecodedVideoFrame>? FrameReady;
    event Action<PlaybackState>? StateChanged;
    event Action<H264StreamInfo>? StreamLoaded;

    PlaybackState State { get; }
    H264StreamInfo? StreamInfo { get; }
    int CurrentFrameIndex { get; }
    int TotalFrames { get; }

    Task<H264StreamInfo> LoadAsync(
        string filePath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
