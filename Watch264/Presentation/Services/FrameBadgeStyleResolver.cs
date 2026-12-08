using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Watch264.Presentation.Services;

internal sealed class FrameBadgeStyleResolver
{
    private static readonly SolidColorBrush KeyframeBackground = CreateFrozenBrush(16, 62, 46);
    private static readonly SolidColorBrush PFrameBackground = CreateFrozenBrush(64, 46, 18);
    private static readonly SolidColorBrush BFrameBackground = CreateFrozenBrush(49, 38, 79);

    public void ApplyStyle(FrameworkElement resourceHost, Border badge, TextBlock text, string label)
    {
        text.Text = label;
        switch (label)
        {
            case "IDR":
            case "I":
                badge.Background = KeyframeBackground;
                text.Foreground = (Brush)resourceHost.FindResource("KeyframeGreenBrush");
                break;
            case "P":
            case "SP":
                badge.Background = PFrameBackground;
                text.Foreground = (Brush)resourceHost.FindResource("PFrameAmberBrush");
                break;
            case "B":
                badge.Background = BFrameBackground;
                text.Foreground = (Brush)resourceHost.FindResource("BFramePurpleBrush");
                break;
            default:
                badge.Background = (Brush)resourceHost.FindResource("HoverBrush");
                text.Foreground = (Brush)resourceHost.FindResource("TextSecondaryBrush");
                break;
        }
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
