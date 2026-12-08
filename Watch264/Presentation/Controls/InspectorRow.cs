using System.Windows;
using System.Windows.Controls;

namespace Watch264.Presentation.Controls;

/// <summary>
/// Displays a label/value metadata row inside an inspector card, optionally hosting custom content
/// (such as a badge) in the value column.
/// </summary>
public class InspectorRow : ContentControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(InspectorRow), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(InspectorRow), new PropertyMetadata("—"));

    public static readonly DependencyProperty ValueToolTipProperty =
        DependencyProperty.Register(nameof(ValueToolTip), typeof(object), typeof(InspectorRow), new PropertyMetadata(null));

    public static readonly DependencyProperty ValueTextTrimmingProperty =
        DependencyProperty.Register(nameof(ValueTextTrimming), typeof(TextTrimming), typeof(InspectorRow), new PropertyMetadata(TextTrimming.None));

    public static readonly DependencyProperty IsMonospaceProperty =
        DependencyProperty.Register(nameof(IsMonospace), typeof(bool), typeof(InspectorRow), new PropertyMetadata(false));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public object? ValueToolTip
    {
        get => GetValue(ValueToolTipProperty);
        set => SetValue(ValueToolTipProperty, value);
    }

    public TextTrimming ValueTextTrimming
    {
        get => (TextTrimming)GetValue(ValueTextTrimmingProperty);
        set => SetValue(ValueTextTrimmingProperty, value);
    }

    public bool IsMonospace
    {
        get => (bool)GetValue(IsMonospaceProperty);
        set => SetValue(IsMonospaceProperty, value);
    }
}
