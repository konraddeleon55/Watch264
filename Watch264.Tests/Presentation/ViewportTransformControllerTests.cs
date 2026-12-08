using Watch264.Presentation.Viewport;

namespace Watch264.Tests.Presentation;

public sealed class ViewportTransformControllerTests
{
    [Fact]
    public void CycleFitMode_CyclesThroughAllModesAndResetsZoomAndOffsets()
    {
        var controller = new ViewportTransformController();
        controller.ZoomIn();

        controller.CycleFitMode();
        Assert.Equal(ViewportFitMode.Actual100, controller.FitMode);
        Assert.Equal(1.0, controller.ZoomFactor);
        Assert.Equal("100%", controller.ZoomButtonLabel);

        controller.CycleFitMode();
        Assert.Equal(ViewportFitMode.Fill, controller.FitMode);
        Assert.Equal("Fill", controller.ZoomButtonLabel);

        controller.CycleFitMode();
        Assert.Equal(ViewportFitMode.Fit, controller.FitMode);
        Assert.Equal("Fit", controller.ZoomButtonLabel);
    }

    [Fact]
    public void ZoomBy_ClampsWithinBoundsAndResetsPanWhenZoomedOutInFitMode()
    {
        var controller = new ViewportTransformController();

        controller.ZoomBy(100.0);
        Assert.Equal(8.0, controller.ZoomFactor);

        controller.BeginPan(10, 10);
        bool moved = controller.UpdatePan(30, 25);
        Assert.True(moved);
        Assert.Equal(20, controller.OffsetX);
        Assert.Equal(15, controller.OffsetY);
        Assert.False(controller.EndPan());

        controller.ZoomBy(0.01);
        Assert.Equal(0.25, controller.ZoomFactor);
        Assert.Equal(0, controller.OffsetX);
        Assert.Equal(0, controller.OffsetY);
    }

    [Fact]
    public void PanBelowThreshold_TreatsReleaseAsClick()
    {
        var controller = new ViewportTransformController();
        controller.ZoomIn();

        controller.BeginPan(100, 100);
        bool moved = controller.UpdatePan(102, 103);
        bool wasClick = controller.EndPan();

        Assert.False(moved);
        Assert.True(wasClick);
    }

    [Fact]
    public void ZoomByWheelDelta_ZoomsInOutAndIgnoresZero()
    {
        var controller = new ViewportTransformController();

        controller.ZoomByWheelDelta(120);
        Assert.Equal(ViewportTransformController.WheelZoomStep, controller.ZoomFactor, precision: 6);

        controller.ZoomByWheelDelta(0);
        Assert.Equal(ViewportTransformController.WheelZoomStep, controller.ZoomFactor, precision: 6);

        controller.ZoomByWheelDelta(-120);
        Assert.Equal(1.0, controller.ZoomFactor, precision: 6);
    }
}
