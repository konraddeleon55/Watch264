namespace Watch264.Presentation.Viewport;

/// <summary>
/// Manages viewport fit mode, zoom factor, and pan offsets independently of WPF controls.
/// </summary>
public sealed class ViewportTransformController
{
    public const double WheelZoomStep = 1.15;
    private const double MinZoom = 0.25;
    private const double MaxZoom = 8.0;
    private const double PanThresholdPixels = 4.0;

    private bool _isPanning;
    private bool _panMoved;
    private double _panStartMouseX;
    private double _panStartMouseY;
    private double _panStartOffsetX;
    private double _panStartOffsetY;

    public ViewportFitMode FitMode { get; private set; } = ViewportFitMode.Fit;
    public double ZoomFactor { get; private set; } = 1.0;
    public double OffsetX { get; private set; }
    public double OffsetY { get; private set; }
    public bool IsPanning => _isPanning;

    public string ZoomButtonLabel => FitMode switch
    {
        ViewportFitMode.Fit => ZoomFactor is > 0.99 and < 1.01 ? "Fit" : $"{ZoomFactor * 100:0}%",
        ViewportFitMode.Actual100 => $"{ZoomFactor * 100:0}%",
        ViewportFitMode.Fill => ZoomFactor is > 0.99 and < 1.01 ? "Fill" : $"Fill {ZoomFactor * 100:0}%",
        _ => "Fit"
    };

    public string ZoomStatusLabel => FitMode switch
    {
        ViewportFitMode.Actual100 => $"100% ({ZoomFactor * 100:0}%)",
        _ => ZoomButtonLabel
    };

    public void CycleFitMode()
    {
        FitMode = FitMode switch
        {
            ViewportFitMode.Fit => ViewportFitMode.Actual100,
            ViewportFitMode.Actual100 => ViewportFitMode.Fill,
            _ => ViewportFitMode.Fit
        };
        ZoomFactor = 1.0;
        OffsetX = 0;
        OffsetY = 0;
    }

    public void ZoomIn() => ZoomBy(WheelZoomStep);

    public void ZoomOut() => ZoomBy(1.0 / WheelZoomStep);

    public void ZoomByWheelDelta(int wheelDelta)
    {
        if (wheelDelta > 0)
        {
            ZoomIn();
        }
        else if (wheelDelta < 0)
        {
            ZoomOut();
        }
    }

    public void ZoomBy(double factor)
    {
        ZoomFactor = Math.Clamp(ZoomFactor * factor, MinZoom, MaxZoom);
        if (ZoomFactor <= 1.0 && FitMode == ViewportFitMode.Fit)
        {
            OffsetX = 0;
            OffsetY = 0;
        }
    }

    public void Reset()
    {
        FitMode = ViewportFitMode.Fit;
        ZoomFactor = 1.0;
        OffsetX = 0;
        OffsetY = 0;
    }

    public void BeginPan(double mouseX, double mouseY)
    {
        _isPanning = true;
        _panMoved = false;
        _panStartMouseX = mouseX;
        _panStartMouseY = mouseY;
        _panStartOffsetX = OffsetX;
        _panStartOffsetY = OffsetY;
    }

    public bool UpdatePan(double mouseX, double mouseY)
    {
        if (!_isPanning)
        {
            return false;
        }

        double dx = mouseX - _panStartMouseX;
        double dy = mouseY - _panStartMouseY;

        if (!_panMoved && (Math.Abs(dx) > PanThresholdPixels || Math.Abs(dy) > PanThresholdPixels))
        {
            _panMoved = true;
        }

        if (_panMoved && (ZoomFactor > 1.01 || FitMode != ViewportFitMode.Fit))
        {
            OffsetX = _panStartOffsetX + dx;
            OffsetY = _panStartOffsetY + dy;
            return true;
        }

        return false;
    }

    public bool EndPan()
    {
        if (!_isPanning)
        {
            return false;
        }

        _isPanning = false;
        return !_panMoved;
    }
}
