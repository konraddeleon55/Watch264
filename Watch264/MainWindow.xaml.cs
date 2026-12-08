using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;
using Watch264.Presentation.Formatting;
using Watch264.Presentation.Models;
using Watch264.Presentation.Services;
using Watch264.Presentation.Viewport;

namespace Watch264;

public partial class MainWindow : Window
{
    private const string DonateUrl = "https://buymeacoffee.com/konraddeleon";

    private readonly IPlaybackController _controller;
    private readonly IMp4Exporter _mp4Exporter;
    private readonly IFileDialogService _fileDialogService;
    private readonly IFrameSnapshotService _snapshotService;
    private readonly IExternalLauncher _externalLauncher;

    private readonly WriteableBitmapRenderer _bitmapRenderer = new();
    private readonly ViewportTransformController _viewportController = new();
    private readonly FullscreenController _fullscreenController = new();
    private readonly KeyboardShortcutHandler _shortcutHandler;
    private readonly UIElement[] _streamDependentHeaderControls;

    private DecodedVideoFrame? _latestPendingFrame;
    private DecodedVideoFrame? _lastRenderedFrame;
    private int _frameDispatchScheduled;

    private CancellationTokenSource? _operationCts;

    public MainWindow(
        IPlaybackController controller,
        IMp4Exporter mp4Exporter,
        IFileDialogService fileDialogService,
        IFrameSnapshotService snapshotService,
        IExternalLauncher? externalLauncher = null)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _mp4Exporter = mp4Exporter ?? throw new ArgumentNullException(nameof(mp4Exporter));
        _fileDialogService = fileDialogService ?? throw new ArgumentNullException(nameof(fileDialogService));
        _snapshotService = snapshotService ?? throw new ArgumentNullException(nameof(snapshotService));
        _externalLauncher = externalLauncher ?? new ShellExternalLauncher();

        InitializeComponent();

        _streamDependentHeaderControls = [SnapshotButton, ExportMp4Button];
        _shortcutHandler = new KeyboardShortcutHandler(
            _controller,
            () => _controller.TotalFrames,
            () => _controller.State,
            new KeyboardShortcutActions(
                OpenFile: () => _ = OpenFileViaDialogAsync(),
                ExportMp4: () => _ = ExportMp4Async(),
                SaveSnapshot: SaveSnapshotPng,
                ToggleLoop: () => BottomTransportBar.ToggleLoop(),
                ToggleInspector: ToggleInspector,
                ToggleFullscreen: ToggleFullscreen,
                ExitFullscreen: () => _fullscreenController.Exit(this, TopHeaderBar, InspectorDrawer),
                AdjustSpeedStep: delta => BottomTransportBar.AdjustSpeedStep(delta),
                ZoomIn: () => ApplyZoomStep(_viewportController.ZoomIn),
                ZoomOut: () => ApplyZoomStep(_viewportController.ZoomOut),
                ResetZoom: () => ResetZoomAndPan(),
                ShowOsd: ShowOsd));

        _controller.FrameReady += Controller_FrameReady;
        _controller.StateChanged += Controller_StateChanged;
        _controller.StreamLoaded += Controller_StreamLoaded;
    }

    public async Task OpenFileAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        await RunCancellableAsync(
            progressTitle: "Indexing H.264 bitstream...",
            work: async (progress, ct) =>
            {
                ResetZoomAndPan(showToast: false);
                await _controller.LoadAsync(filePath, progress, ct);
            },
            successMessage: $"Loaded {Path.GetFileName(filePath)}",
            cancelledMessage: "Load cancelled",
            errorTitle: "Watch264 — Open Error",
            errorMessage: ex => $"Could not open '{filePath}':\n\n{ex.Message}");
    }

    private async Task OpenFileViaDialogAsync()
    {
        string? filePath = _fileDialogService.ShowOpenH264Dialog();
        if (filePath is not null)
        {
            await OpenFileAsync(filePath);
        }
    }

    private async Task RunCancellableAsync(
        string progressTitle,
        Func<IProgress<double>, CancellationToken, Task> work,
        string? successMessage,
        string cancelledMessage,
        string errorTitle,
        Func<Exception, string> errorMessage)
    {
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        CancellationToken ct = _operationCts.Token;

        ProgressOverlay.Show(progressTitle);
        var progress = new Progress<double>(ProgressOverlay.UpdateProgress);

        try
        {
            await work(progress, ct);
            if (!string.IsNullOrEmpty(successMessage))
            {
                ShowOsd(successMessage);
            }
        }
        catch (OperationCanceledException)
        {
            ShowOsd(cancelledMessage);
        }
        catch (Exception ex)
        {
            _fileDialogService.ShowError(errorTitle, errorMessage(ex));
        }
        finally
        {
            ProgressOverlay.Hide();
        }
    }

    private void Controller_StreamLoaded(H264StreamInfo info)
    {
        Dispatcher.BeginInvoke(() =>
        {
            EmptyStateOverlay.Visibility = Visibility.Collapsed;
            HeaderFileNameText.Text = info.FileName;
            Title = $"{info.FileName} — Watch264";

            double fps = _controller.EffectiveFps;
            CodecPillText.Text = MediaMetadataFormatter.FormatCodecPill(info, fps);
            CodecPillBorder.Visibility = Visibility.Visible;

            bool hasFrames = info.AccessUnits.Count > 0;
            foreach (UIElement control in _streamDependentHeaderControls)
            {
                control.IsEnabled = hasFrames;
            }

            InspectorDrawer.UpdateStreamDetails(info, fps);
            InspectorDrawer.PopulateKeyframes(info, fps);
            BottomTransportBar.ConfigureForStream(info, fps);
        });
    }

    private void Controller_StateChanged(PlaybackState state)
    {
        Dispatcher.BeginInvoke(() => BottomTransportBar.SetPlayingState(state == PlaybackState.Playing));
    }

    private void Controller_FrameReady(DecodedVideoFrame frame)
    {
        DecodedVideoFrame? dropped = Interlocked.Exchange(ref _latestPendingFrame, frame);
        dropped?.ReleaseBuffer();
        if (Interlocked.CompareExchange(ref _frameDispatchScheduled, 1, 0) == 0)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Render, RenderLatestPendingFrame);
        }
    }

    private void RenderLatestPendingFrame()
    {
        Interlocked.Exchange(ref _frameDispatchScheduled, 0);
        DecodedVideoFrame? frame = Interlocked.Exchange(ref _latestPendingFrame, null);
        if (frame is null)
        {
            return;
        }

        (System.Windows.Media.Imaging.WriteableBitmap bitmap, bool sizeChanged) = _bitmapRenderer.Render(frame);
        if (sizeChanged)
        {
            VideoImage.Source = bitmap;
            ApplyZoomAndPan();
        }

        DecodedVideoFrame? previousFrame = _lastRenderedFrame;
        _lastRenderedFrame = frame;
        previousFrame?.ReleaseBuffer();

        H264StreamInfo? info = _controller.StreamInfo;
        double fps = _controller.EffectiveFps;
        BottomTransportBar.UpdateFramePosition(info, frame.FrameIndex, fps, frame.PictureType);
        InspectorDrawer.UpdateCurrentFrame(info, frame.FrameIndex, fps, frame.PictureType);
    }

    private void ShowOsd(string message)
    {
        if (!IsLoaded)
        {
            return;
        }

        OsdToast.Show(message);
    }

    private void ShowZoomOsd() => ShowOsd($"Zoom: {_viewportController.ZoomFactor * 100:0}%");

    private void ApplyZoomStep(Action zoomAction)
    {
        zoomAction();
        ApplyZoomAndPan();
        ShowZoomOsd();
    }

    private void TogglePlayPauseWithOsd()
    {
        _controller.TogglePlayPause();
        ShowOsd(_controller.State == PlaybackState.Playing ? "Playing" : "Paused");
    }

    private void ToggleInspector()
    {
        bool open = !(InspectorToggle.IsChecked == true);
        InspectorToggle.IsChecked = open;
        ApplyInspectorVisibility(open);
    }

    private void ApplyInspectorVisibility(bool open)
    {
        InspectorDrawer.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
    }

    // --- Header & Overlay Event Handlers ---

    private async void OpenButton_Click(object sender, RoutedEventArgs e) => await OpenFileViaDialogAsync();

    private async void EmptyStateOverlay_OpenRequested(object? sender, EventArgs e) => await OpenFileViaDialogAsync();

    private void SnapshotButton_Click(object sender, RoutedEventArgs e) => SaveSnapshotPng();

    private void SaveSnapshotPng()
    {
        if (_lastRenderedFrame is null || _controller.StreamInfo is null)
        {
            return;
        }

        string defaultName = $"{Path.GetFileNameWithoutExtension(_controller.StreamInfo.FileName)}_frame{_lastRenderedFrame.FrameIndex}.png";
        string? outputPath = _fileDialogService.ShowSavePngDialog(defaultName);
        if (outputPath is null)
        {
            return;
        }

        try
        {
            _snapshotService.SavePng(_lastRenderedFrame, outputPath);
            ShowOsd($"Saved {Path.GetFileName(outputPath)}");
        }
        catch (Exception ex)
        {
            _fileDialogService.ShowError("Watch264", $"Failed to save snapshot:\n{ex.Message}");
        }
    }

    private async void ExportMp4Button_Click(object sender, RoutedEventArgs e) => await ExportMp4Async();

    private async Task ExportMp4Async()
    {
        H264StreamInfo? info = _controller.StreamInfo;
        if (info is null)
        {
            return;
        }

        string defaultName = $"{Path.GetFileNameWithoutExtension(info.FileName)}.mp4";
        string? outputPath = _fileDialogService.ShowSaveMp4Dialog(defaultName);
        if (outputPath is null)
        {
            return;
        }

        double fps = _controller.EffectiveFps;
        string inputPath = info.FilePath;
        int totalFrames = info.AccessUnits.Count;

        await RunCancellableAsync(
            progressTitle: "Remuxing lossless MP4...",
            work: (progress, ct) => Task.Run(
                () => _mp4Exporter.ExportToMp4(inputPath, outputPath, fps, totalFrames, progress, ct),
                ct),
            successMessage: $"Exported {Path.GetFileName(outputPath)}",
            cancelledMessage: "MP4 export cancelled",
            errorTitle: "Watch264 — Export Error",
            errorMessage: ex => $"MP4 export failed:\n\n{ex.Message}");
    }

    private void ProgressOverlay_CancelRequested(object? sender, EventArgs e) => _operationCts?.Cancel();

    private void InspectorToggle_Click(object sender, RoutedEventArgs e) =>
        ApplyInspectorVisibility(InspectorToggle.IsChecked == true);

    private void FullscreenButton_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void DonateButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _externalLauncher.OpenUrl(DonateUrl);
        }
        catch (Exception ex)
        {
            ShowOsd("Could not open link: " + ex.Message);
        }
    }

    // --- TransportBar & InspectorPanel Event Handlers ---

    private void TransportBar_PlayPauseRequested(object? sender, EventArgs e) => TogglePlayPauseWithOsd();

    private void TransportBar_StopRequested(object? sender, EventArgs e)
    {
        _controller.Stop();
        ShowOsd("Stopped");
    }

    private void TransportBar_StepForwardRequested(object? sender, EventArgs e) => _controller.StepForward();

    private void TransportBar_StepBackwardRequested(object? sender, EventArgs e) => _controller.StepBackward();

    private void TransportBar_PreviousKeyframeRequested(object? sender, EventArgs e)
    {
        _controller.JumpToPreviousKeyframe();
        ShowOsd("Previous Keyframe");
    }

    private void TransportBar_NextKeyframeRequested(object? sender, EventArgs e)
    {
        _controller.JumpToNextKeyframe();
        ShowOsd("Next Keyframe");
    }

    private void TransportBar_LoopChanged(bool loop)
    {
        _controller.SetLoop(loop);
        ShowOsd(loop ? "Loop: On" : "Loop: Off");
    }

    private void TransportBar_FpsOverrideChanged(double? fpsOverride)
    {
        _controller.SetFpsOverride(fpsOverride);
        if (_controller.StreamInfo is not { } info)
        {
            return;
        }

        double effectiveFps = _controller.EffectiveFps;
        ShowOsd(fpsOverride.HasValue ? $"FPS: {fpsOverride.Value:0.##}" : $"FPS: Auto ({effectiveFps:0.##})");

        InspectorDrawer.UpdateStreamDetails(info, effectiveFps);
        InspectorDrawer.PopulateKeyframes(info, effectiveFps);
        BottomTransportBar.UpdateTimelineLabels(info, _controller.CurrentFrameIndex, effectiveFps);
    }

    private void TransportBar_PlaybackSpeedChanged(double speed)
    {
        _controller.SetPlaybackSpeed(speed);
        if (_controller.StreamInfo is not null)
        {
            ShowOsd($"Speed: {speed:0.##}x");
        }
    }

    private void TransportBar_SeekRequested(int targetFrame)
    {
        if (_controller.StreamInfo is not { } info)
        {
            return;
        }

        BottomTransportBar.UpdateTimelineLabels(info, targetFrame, _controller.EffectiveFps);
        _controller.SeekToFrame(targetFrame);
    }

    private void TransportBar_ZoomModeCycleRequested(object? sender, EventArgs e)
    {
        _viewportController.CycleFitMode();
        ApplyZoomAndPan();
        ShowOsd($"View: {_viewportController.ZoomButtonLabel}");
    }

    private void TransportBar_FullscreenRequested(object? sender, EventArgs e) => ToggleFullscreen();

    private void InspectorDrawer_KeyframeSelected(KeyframeListItem item)
    {
        _controller.SeekToFrame(item.FrameIndex);
        ShowOsd($"Keyframe #{item.FrameIndex}");
    }

    // --- Zoom, Pan & Viewport Interactions ---

    private void ApplyZoomAndPan()
    {
        VideoImage.Stretch = _viewportController.FitMode switch
        {
            ViewportFitMode.Actual100 => Stretch.None,
            ViewportFitMode.Fill => Stretch.UniformToFill,
            _ => Stretch.Uniform
        };
        VideoScaleTransform.ScaleX = _viewportController.ZoomFactor;
        VideoScaleTransform.ScaleY = _viewportController.ZoomFactor;
        VideoTranslateTransform.X = _viewportController.OffsetX;
        VideoTranslateTransform.Y = _viewportController.OffsetY;
        BottomTransportBar.UpdateZoomLabels(_viewportController.ZoomButtonLabel, _viewportController.ZoomStatusLabel);
    }

    private void ResetZoomAndPan(bool showToast = true)
    {
        _viewportController.Reset();
        ApplyZoomAndPan();
        if (showToast)
        {
            ShowOsd("Zoom: Fit");
        }
    }

    private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_controller.StreamInfo is null)
        {
            return;
        }

        ApplyZoomStep(() => _viewportController.ZoomByWheelDelta(e.Delta));
    }

    private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_controller.StreamInfo is null)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ToggleFullscreen();
            return;
        }

        Point start = e.GetPosition(ViewportBorder);
        _viewportController.BeginPan(start.X, start.Y);
        ViewportBorder.CaptureMouse();
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_viewportController.IsPanning)
        {
            return;
        }

        Point current = e.GetPosition(ViewportBorder);
        if (_viewportController.UpdatePan(current.X, current.Y))
        {
            VideoTranslateTransform.X = _viewportController.OffsetX;
            VideoTranslateTransform.Y = _viewportController.OffsetY;
        }
    }

    private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_viewportController.IsPanning)
        {
            return;
        }

        bool wasClick = _viewportController.EndPan();
        ViewportBorder.ReleaseMouseCapture();

        if (wasClick && _controller.StreamInfo is not null)
        {
            TogglePlayPauseWithOsd();
        }
    }

    // --- Fullscreen & Keyboard Shortcuts ---

    private void ToggleFullscreen()
    {
        if (_fullscreenController.Toggle(this, TopHeaderBar, InspectorDrawer, InspectorToggle.IsChecked == true))
        {
            ShowOsd("Fullscreen (Esc or F to exit)");
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_shortcutHandler.HandleKeyDown(e))
        {
            e.Handled = true;
        }
    }

    // --- Drag and Drop ---

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (HasDroppedFile(e))
        {
            e.Effects = DragDropEffects.Copy;
            DragOverlay.Visibility = Visibility.Visible;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = HasDroppedFile(e) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;

        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && File.Exists(files[0]))
        {
            await OpenFileAsync(files[0]);
        }
    }

    private static bool HasDroppedFile(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) &&
        e.Data.GetData(DataFormats.FileDrop) is string[] files &&
        files.Length > 0 &&
        File.Exists(files[0]);

    protected override void OnClosing(CancelEventArgs e)
    {
        OsdToast.Stop();
        InspectorDrawer.CancelPendingWork();
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _controller.Dispose();
        Interlocked.Exchange(ref _latestPendingFrame, null)?.ReleaseBuffer();
        _lastRenderedFrame?.ReleaseBuffer();
        _lastRenderedFrame = null;
        base.OnClosing(e);
    }
}
