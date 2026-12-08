using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Watch264.Domain.Entities;

namespace Watch264.Presentation.Services;

internal sealed class KeyframeTickRenderer
{
    public void Render(Canvas canvas, FrameworkElement resourceHost, H264StreamInfo? info)
    {
        canvas.Children.Clear();
        if (info is null || info.AccessUnits.Count <= 1 || info.KeyframeIndices.Count == 0)
        {
            return;
        }

        double width = canvas.ActualWidth;
        if (width <= 12)
        {
            return;
        }

        int maxFrame = info.AccessUnits.Count - 1;
        IReadOnlyList<int> keyframes = info.KeyframeIndices;
        int step = keyframes.Count > 200 ? (int)Math.Ceiling(keyframes.Count / 200.0) : 1;
        var brush = (Brush)resourceHost.FindResource("KeyframeGreenBrush");

        // Offset by thumb half-width (~6px) so ticks align with slider track positions.
        const double pad = 6.0;
        double trackWidth = Math.Max(1.0, width - (pad * 2));

        for (int i = 0; i < keyframes.Count; i += step)
        {
            double ratio = (double)keyframes[i] / maxFrame;
            double x = pad + (ratio * trackWidth);
            var tick = new Rectangle
            {
                Width = 1.5,
                Height = 5,
                Fill = brush,
                Opacity = 0.7
            };
            Canvas.SetLeft(tick, x);
            Canvas.SetTop(tick, 4);
            canvas.Children.Add(tick);
        }
    }
}
