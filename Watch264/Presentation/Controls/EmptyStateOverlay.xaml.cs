using System.Windows;
using System.Windows.Controls;

namespace Watch264.Presentation.Controls;

public partial class EmptyStateOverlay : UserControl
{
    public EmptyStateOverlay()
    {
        InitializeComponent();
    }

    public event EventHandler? OpenRequested;

    private void OpenButton_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, EventArgs.Empty);
}
