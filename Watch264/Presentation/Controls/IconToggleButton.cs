using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Watch264.Presentation.Controls;

/// <summary>
/// A styled toggle button that displays a vector icon next to a text label.
/// </summary>
public class IconToggleButton : ToggleButton
{
    public static readonly DependencyProperty IconDataProperty =
        DependencyProperty.Register(nameof(IconData), typeof(Geometry), typeof(IconToggleButton), new PropertyMetadata(null));

    public static readonly DependencyProperty IconStrokeProperty =
        DependencyProperty.Register(nameof(IconStroke), typeof(Brush), typeof(IconToggleButton), new PropertyMetadata(null));

    public static readonly DependencyProperty IconFillProperty =
        DependencyProperty.Register(nameof(IconFill), typeof(Brush), typeof(IconToggleButton), new PropertyMetadata(null));

    public static readonly DependencyProperty IconStrokeThicknessProperty =
        DependencyProperty.Register(nameof(IconStrokeThickness), typeof(double), typeof(IconToggleButton), new PropertyMetadata(1.3));

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(nameof(IconSize), typeof(double), typeof(IconToggleButton), new PropertyMetadata(14.0));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(IconToggleButton), new PropertyMetadata(string.Empty));

    public Geometry? IconData
    {
        get => (Geometry?)GetValue(IconDataProperty);
        set => SetValue(IconDataProperty, value);
    }

    public Brush? IconStroke
    {
        get => (Brush?)GetValue(IconStrokeProperty);
        set => SetValue(IconStrokeProperty, value);
    }

    public Brush? IconFill
    {
        get => (Brush?)GetValue(IconFillProperty);
        set => SetValue(IconFillProperty, value);
    }

    public double IconStrokeThickness
    {
        get => (double)GetValue(IconStrokeThicknessProperty);
        set => SetValue(IconStrokeThicknessProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
