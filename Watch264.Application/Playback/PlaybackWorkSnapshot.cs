using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;

namespace Watch264.Application.Playback;

internal readonly record struct PlaybackWorkSnapshot(
    int? SeekTarget,
    int StepDelta,
    bool IsPlaying,
    bool ResetClock,
    double Fps,
    double Speed,
    bool Loop,
    IH264DecoderSession? Decoder,
    H264StreamInfo? StreamInfo);

internal readonly record struct DecoderWorkSnapshot(
    int? SeekTarget,
    int StepDelta,
    bool IsPlaying,
    bool Loop,
    IH264DecoderSession? Decoder,
    H264StreamInfo? StreamInfo);

internal readonly record struct PresenterWorkSnapshot(
    bool IsPlaying,
    bool ResetClock,
    bool HasPendingSeek,
    double Fps,
    double Speed,
    bool HasDecoder);
