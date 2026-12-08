using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Watch264.Presentation.Services;

internal sealed class OsdNotificationController
{
    private readonly Border _osdBorder;
    private readonly TextBlock _osdText;
    private readonly DispatcherTimer _timer;

    public OsdNotificationController(Border osdBorder, TextBlock osdText)
    {
        _osdBorder = osdBorder;
        _osdText = osdText;
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1600)
        };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
            _osdBorder.BeginAnimation(UIElement.OpacityProperty, fade);
        };
    }

    public void Show(string message)
    {
        _osdText.Text = message;
        _osdBorder.BeginAnimation(UIElement.OpacityProperty, null);
        _osdBorder.Opacity = 1.0;
        _timer.Stop();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();
}
