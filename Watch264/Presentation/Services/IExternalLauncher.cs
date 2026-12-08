using System.Diagnostics;

namespace Watch264.Presentation.Services;

public interface IExternalLauncher
{
    void OpenUrl(string url);
}

internal sealed class ShellExternalLauncher : IExternalLauncher
{
    public void OpenUrl(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
