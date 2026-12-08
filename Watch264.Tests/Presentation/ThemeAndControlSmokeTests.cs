using System.Windows;
using System.Windows.Media;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;
using Watch264.Presentation.Controls;
using Watch264.Presentation.Services;

namespace Watch264.Tests.Presentation;

public sealed class ThemeAndControlSmokeTests
{
    private static readonly object AppInitLock = new();

    [Fact]
    public void AppResourcesAndMainWindow_LoadWithoutMissingResourcesOrXamlErrors()
    {
        RunOnSta(() =>
        {
            EnsureAppResourcesLoaded();

            ResourceDictionary resources = System.Windows.Application.Current!.Resources;
            Assert.NotNull(resources["SelectedBrush"]);
            Assert.NotNull(resources["TrackBrush"]);
            Assert.NotNull(resources["ViewportBgBrush"]);
            Assert.NotNull(resources["AccentSoftBrush"]);
            Assert.NotNull(resources["OsdBgBrush"]);
            Assert.NotNull(resources["DragOverlayBgBrush"]);
            Assert.NotNull(resources["ModalBackdropBrush"]);
            Assert.NotNull(resources["DonateHeartBrush"]);
            Assert.NotNull(resources["MuteDangerBrush"]);
            Assert.NotNull(resources["PlayIcon"]);
            Assert.NotNull(resources["PauseIcon"]);
            Assert.NotNull(resources["FullscreenIcon"]);
            Assert.NotNull(resources["InspectorLabelStyle"]);
            Assert.NotNull(resources["SectionHeaderStyle"]);
            Assert.NotNull(resources["CardBorderStyle"]);

            var window = new MainWindow(
                new StubPlaybackController(),
                new StubMp4Exporter(),
                new StubFileDialogService(),
                new StubFrameSnapshotService(),
                new StubExternalLauncher());

            Assert.NotNull(window);
            Assert.NotNull(window.FindName("InspectorDrawer"));
            Assert.NotNull(window.FindName("BottomTransportBar"));
            Assert.NotNull(window.FindName("ProgressOverlay"));
            Assert.NotNull(window.FindName("OsdToast"));
            Assert.NotNull(window.FindName("EmptyStateOverlay"));

            var iconToggle = Assert.IsType<IconToggleButton>(window.FindName("InspectorToggle"));
            Assert.NotNull(iconToggle.IconData);
            Assert.Equal("Inspector", iconToggle.Text);
            Assert.Same(iconToggle.Foreground, iconToggle.IconStroke);

            var snapshotButton = Assert.IsType<IconTextButton>(window.FindName("SnapshotButton"));
            Assert.NotNull(snapshotButton.IconData);
            Assert.Equal("Snapshot", snapshotButton.Text);
            Assert.False(snapshotButton.IsEnabled);

            window.Close();
        });
    }

    private static void EnsureAppResourcesLoaded()
    {
        lock (AppInitLock)
        {
            if (System.Windows.Application.Current is null)
            {
                var app = new Watch264.App();
                app.InitializeComponent();
            }
        }
    }

    private static void RunOnSta(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured is not null)
        {
            throw new AggregateException("STA WPF test failed.", captured);
        }
    }

    private sealed class StubPlaybackController : IPlaybackController
    {
        public event Action<DecodedVideoFrame>? FrameReady { add { } remove { } }
        public event Action<PlaybackState>? StateChanged { add { } remove { } }
        public event Action<H264StreamInfo>? StreamLoaded { add { } remove { } }
        public PlaybackState State => PlaybackState.Empty;
        public H264StreamInfo? StreamInfo => null;
        public int CurrentFrameIndex => 0;
        public int TotalFrames => 0;
        public double? FpsOverride => null;
        public double EffectiveFps => 30.0;
        public double PlaybackSpeed => 1.0;
        public bool IsLooping => false;
        public Task<H264StreamInfo> LoadAsync(string filePath, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public void Play() { }
        public void Pause() { }
        public void TogglePlayPause() { }
        public void Stop() { }
        public void SeekToFrame(int frameIndex) { }
        public void StepForward() { }
        public void StepBackward() { }
        public void JumpToNextKeyframe() { }
        public void JumpToPreviousKeyframe() { }
        public void JumpBySeconds(double deltaSeconds) { }
        public void SetFpsOverride(double? fps) { }
        public void SetPlaybackSpeed(double speed) { }
        public void SetLoop(bool loop) { }
        public void Dispose() { }
    }

    private sealed class StubMp4Exporter : IMp4Exporter
    {
        public void ExportToMp4(string inputPath, string outputPath, double fps, int expectedTotalFrames = 0, IProgress<double>? progress = null, CancellationToken cancellationToken = default) { }
    }

    private sealed class StubFileDialogService : IFileDialogService
    {
        public string? ShowOpenH264Dialog() => null;
        public string? ShowSavePngDialog(string defaultFileName) => null;
        public string? ShowSaveMp4Dialog(string defaultFileName) => null;
        public void ShowError(string title, string message) { }
    }

    private sealed class StubFrameSnapshotService : IFrameSnapshotService
    {
        public void SavePng(DecodedVideoFrame frame, string outputPath) { }
    }

    private sealed class StubExternalLauncher : IExternalLauncher
    {
        public void OpenUrl(string url) { }
    }
}
