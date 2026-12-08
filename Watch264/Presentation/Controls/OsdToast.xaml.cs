using System.Windows.Controls;
using Watch264.Presentation.Services;

namespace Watch264.Presentation.Controls;

public partial class OsdToast : UserControl
{
    private readonly OsdNotificationController _controller;

    public OsdToast()
    {
        InitializeComponent();
        _controller = new OsdNotificationController(OsdBorder, OsdText);
    }

    public void Show(string message) => _controller.Show(message);

    public void Stop() => _controller.Stop();
}
