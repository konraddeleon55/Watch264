namespace Watch264.Presentation.Services;

/// <summary>
/// Manages volume level, mute state, speaker icon visibility state, and scroll-wheel stepping
/// independently of WPF controls.
/// </summary>
public sealed class VolumeController
{
    public const double MinVolume = 0.0;
    public const double MaxVolume = 100.0;
    public const double WheelStep = 5.0;
    private const double HighVolumeThreshold = 50.0;

    public double Volume { get; private set; } = MaxVolume;
    public double LastNonZeroVolume { get; private set; } = MaxVolume;

    public bool IsMuted => Volume <= MinVolume;
    public bool ShowWave1 => Volume > MinVolume;
    public bool ShowWave2 => Volume > HighVolumeThreshold;

    public string ApplyVolume(double value)
    {
        double clamped = double.IsNaN(value) ? MinVolume : Math.Clamp(value, MinVolume, MaxVolume);
        Volume = clamped;
        if (clamped > MinVolume)
        {
            LastNonZeroVolume = clamped;
        }

        return IsMuted ? "Muted" : $"Volume {clamped:0}%";
    }

    public double AdjustByWheelDelta(int wheelDelta)
    {
        double delta = wheelDelta > 0 ? WheelStep : -WheelStep;
        return Math.Clamp(Volume + delta, MinVolume, MaxVolume);
    }

    public double GetToggleMuteTarget() => Volume > MinVolume ? MinVolume : LastNonZeroVolume;
}
