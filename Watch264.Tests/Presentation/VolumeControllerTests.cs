using Watch264.Presentation.Services;

namespace Watch264.Tests.Presentation;

public sealed class VolumeControllerTests
{
    [Fact]
    public void ApplyVolume_UpdatesWaveStatesAndOsdText()
    {
        var controller = new VolumeController();
        Assert.Equal(100.0, controller.Volume);
        Assert.False(controller.IsMuted);
        Assert.True(controller.ShowWave1);
        Assert.True(controller.ShowWave2);

        Assert.Equal("Volume 40%", controller.ApplyVolume(40));
        Assert.False(controller.IsMuted);
        Assert.True(controller.ShowWave1);
        Assert.False(controller.ShowWave2);
        Assert.Equal(40.0, controller.LastNonZeroVolume);

        Assert.Equal("Muted", controller.ApplyVolume(0));
        Assert.True(controller.IsMuted);
        Assert.False(controller.ShowWave1);
        Assert.False(controller.ShowWave2);
        Assert.Equal(40.0, controller.LastNonZeroVolume);

        Assert.Equal(40.0, controller.GetToggleMuteTarget());
    }

    [Fact]
    public void ToggleMute_AlternatesBetweenZeroAndLastNonZero()
    {
        var controller = new VolumeController();
        controller.ApplyVolume(75);

        double mutedTarget = controller.GetToggleMuteTarget();
        Assert.Equal(0.0, mutedTarget);

        controller.ApplyVolume(mutedTarget);
        Assert.Equal(75.0, controller.GetToggleMuteTarget());
    }

    [Fact]
    public void AdjustByWheelDelta_StepsByFiveAndClamps()
    {
        var controller = new VolumeController();
        controller.ApplyVolume(98);
        Assert.Equal(100.0, controller.AdjustByWheelDelta(120));

        controller.ApplyVolume(3);
        Assert.Equal(0.0, controller.AdjustByWheelDelta(-120));

        controller.ApplyVolume(50);
        Assert.Equal(55.0, controller.AdjustByWheelDelta(120));
        Assert.Equal(45.0, controller.AdjustByWheelDelta(-120));
    }
}
