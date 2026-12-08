using System.Windows;

namespace Watch264.Presentation.Services;

internal sealed class FullscreenController
{
    private bool _isFullscreen;
    private WindowStyle _savedWindowStyle;
    private WindowState _savedWindowState;
    private ResizeMode _savedResizeMode;
    private bool _savedInspectorOpen;

    public bool Toggle(
        Window window,
        UIElement topHeaderBar,
        UIElement inspectorDrawer,
        bool isInspectorOpen)
    {
        if (!_isFullscreen)
        {
            _savedWindowStyle = window.WindowStyle;
            _savedWindowState = window.WindowState;
            _savedResizeMode = window.ResizeMode;
            _savedInspectorOpen = isInspectorOpen;

            topHeaderBar.Visibility = Visibility.Collapsed;
            inspectorDrawer.Visibility = Visibility.Collapsed;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.WindowState = WindowState.Maximized;
            _isFullscreen = true;
            return true;
        }

        Exit(window, topHeaderBar, inspectorDrawer);
        return false;
    }

    public bool Exit(Window window, UIElement topHeaderBar, UIElement inspectorDrawer)
    {
        if (!_isFullscreen)
        {
            return false;
        }

        window.WindowStyle = _savedWindowStyle;
        window.ResizeMode = _savedResizeMode;
        window.WindowState = _savedWindowState;
        topHeaderBar.Visibility = Visibility.Visible;
        inspectorDrawer.Visibility = _savedInspectorOpen ? Visibility.Visible : Visibility.Collapsed;
        _isFullscreen = false;
        return true;
    }
}
