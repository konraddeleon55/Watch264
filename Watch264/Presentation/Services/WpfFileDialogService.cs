using System.Windows;
using Microsoft.Win32;

namespace Watch264.Presentation.Services;

public sealed class WpfFileDialogService : IFileDialogService
{
    public string? ShowOpenH264Dialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open H.264 Bitstream",
            Filter = "H.264 Bitstreams (*.264;*.h264;*.avc)|*.264;*.h264;*.avc|All Files (*.*)|*.*"
        };

        return ShowDialog(dialog);
    }

    public string? ShowSavePngDialog(string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Frame Snapshot",
            Filter = "PNG Image (*.png)|*.png",
            FileName = defaultFileName
        };

        return ShowDialog(dialog);
    }

    public string? ShowSaveMp4Dialog(string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Lossless MP4",
            Filter = "MP4 Video (*.mp4)|*.mp4",
            FileName = defaultFileName
        };

        return ShowDialog(dialog);
    }

    public void ShowError(string title, string message)
    {
        Window? owner = System.Windows.Application.Current?.MainWindow;
        if (owner is not null)
        {
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        else
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string? ShowDialog(FileDialog dialog)
    {
        Window? owner = System.Windows.Application.Current?.MainWindow;
        bool? result = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return result == true ? dialog.FileName : null;
    }
}
