using System.Windows;
using System.Windows.Controls;
using Watch264.Presentation.Services;

namespace Watch264.Presentation.Controls;

public partial class FrameTypeBadge : UserControl
{
    public static readonly DependencyProperty BadgePaddingProperty =
        DependencyProperty.Register(
            nameof(BadgePadding),
            typeof(Thickness),
            typeof(FrameTypeBadge),
            new PropertyMetadata(new Thickness(7, 2, 7, 2)));

    private readonly FrameBadgeStyleResolver _styleResolver = new();

    public FrameTypeBadge()
    {
        InitializeComponent();
    }

    public Thickness BadgePadding
    {
        get => (Thickness)GetValue(BadgePaddingProperty);
        set => SetValue(BadgePaddingProperty, value);
    }

    public string Label => BadgeText.Text;

    public void SetLabel(string label)
    {
        _styleResolver.ApplyStyle(this, BadgeBorder, BadgeText, label);
    }
}
