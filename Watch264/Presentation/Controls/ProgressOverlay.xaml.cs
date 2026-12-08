using System.Windows;
using System.Windows.Controls;

namespace Watch264.Presentation.Controls;

public partial class ProgressOverlay : UserControl
{
    public ProgressOverlay()
    {
        InitializeComponent();
    }

    public event EventHandler? CancelRequested;

    public void Show(string title)
    {
        ProgressTitleText.Text = title;
        OperationProgressBar.Value = 0;
        ProgressPercentText.Text = "0%";
        Visibility = Visibility.Visible;
    }

    public void UpdateProgress(double fraction)
    {
        double pct = Math.Clamp(fraction * 100.0, 0.0, 100.0);
        OperationProgressBar.Value = pct;
        ProgressPercentText.Text = $"{pct:0}%";
    }

    public void Hide() => Visibility = Visibility.Collapsed;

    private void CancelButton_Click(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);
}
