using System.ComponentModel;
using System.Runtime.CompilerServices;
using Watch264.Domain.Entities;
using Watch264.Presentation.Formatting;

namespace Watch264.Presentation.ViewModels;

/// <summary>
/// Holds formatted stream metadata for the Inspector panel.
/// </summary>
public sealed class StreamDetailsViewModel : INotifyPropertyChanged
{
    private const string Placeholder = "—";

    private string _fileName = Placeholder;
    private string? _filePath;
    private string _fileSize = Placeholder;
    private string _resolution = Placeholder;
    private string _profile = Placeholder;
    private string _chroma = Placeholder;
    private string _vuiFps = Placeholder;
    private string _totalFrames = Placeholder;
    private string _duration = Placeholder;
    private string _keyframes = Placeholder;
    private string _avgGop = Placeholder;
    private string _bitrate = Placeholder;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string FileName { get => _fileName; private set => SetField(ref _fileName, value); }
    public string? FilePath { get => _filePath; private set => SetField(ref _filePath, value); }
    public string FileSize { get => _fileSize; private set => SetField(ref _fileSize, value); }
    public string Resolution { get => _resolution; private set => SetField(ref _resolution, value); }
    public string Profile { get => _profile; private set => SetField(ref _profile, value); }
    public string Chroma { get => _chroma; private set => SetField(ref _chroma, value); }
    public string VuiFps { get => _vuiFps; private set => SetField(ref _vuiFps, value); }
    public string TotalFrames { get => _totalFrames; private set => SetField(ref _totalFrames, value); }
    public string Duration { get => _duration; private set => SetField(ref _duration, value); }
    public string Keyframes { get => _keyframes; private set => SetField(ref _keyframes, value); }
    public string AvgGop { get => _avgGop; private set => SetField(ref _avgGop, value); }
    public string Bitrate { get => _bitrate; private set => SetField(ref _bitrate, value); }

    public void Update(H264StreamInfo info, double effectiveFps)
    {
        ArgumentNullException.ThrowIfNull(info);

        double durationSec = MediaMetadataFormatter.FrameToSeconds(info.AccessUnits.Count, effectiveFps);
        double bitrateBps = info.EstimatedBitrateBps(effectiveFps);

        FileName = info.FileName;
        FilePath = info.FilePath;
        FileSize = MediaMetadataFormatter.FormatBytes(info.FileSizeBytes);
        Resolution = info.Sps is not null ? $"{info.Sps.Width} × {info.Sps.Height}" : "Unknown";
        Profile = info.Sps is not null ? $"{info.Sps.ProfileName} {info.Sps.LevelText}" : "Unknown";
        Chroma = info.Sps is not null ? $"{info.Sps.ChromaFormatName} • {info.Sps.BitDepthLuma}-bit" : "Unknown";
        VuiFps = MediaMetadataFormatter.FormatVuiFps(info);
        TotalFrames = $"{info.AccessUnits.Count:N0}";
        Duration = MediaMetadataFormatter.FormatTimecode(durationSec);
        Keyframes = $"{info.KeyframeIndices.Count:N0}";
        AvgGop = $"{info.AverageGopLength:0.#} frames";
        Bitrate = MediaMetadataFormatter.FormatBitrate(bitrateBps);
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
