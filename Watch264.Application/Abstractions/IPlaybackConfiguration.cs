namespace Watch264.Application.Abstractions;

public interface IPlaybackConfiguration
{
    double? FpsOverride { get; }
    double EffectiveFps { get; }
    double PlaybackSpeed { get; }
    bool IsLooping { get; }

    void SetFpsOverride(double? fps);
    void SetPlaybackSpeed(double speed);
    void SetLoop(bool loop);
}
