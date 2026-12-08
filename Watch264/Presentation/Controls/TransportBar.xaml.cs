using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Watch264.Domain.Entities;
using Watch264.Presentation.Formatting;
using Watch264.Presentation.Services;

namespace Watch264.Presentation.Controls;

public partial class TransportBar : UserControl
{
    private readonly Geometry _playGeometry;
    private readonly Geometry _pauseGeometry;
    private readonly KeyframeTickRenderer _keyframeTickRenderer = new();
    private readonly VolumeController _volumeController = new();
    private readonly UIElement[] _streamDependentControls;

    private H264StreamInfo? _streamInfo;
    private bool _isUpdatingSliderFromPlayer;
    private bool _isDraggingSlider;

    public TransportBar()
    {
        InitializeComponent();

        _playGeometry = (Geometry)FindResource("PlayIcon");
        _pauseGeometry = (Geometry)FindResource("PauseIcon");
        _streamDependentControls =
        [
            TimelineSlider,
            PlayPauseButton,
            StepBackButton,
            StepForwardButton,
            PrevKeyframeButton,
            NextKeyframeButton,
            StopButton
        ];
    }

    public event EventHandler? PlayPauseRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? StepBackwardRequested;
    public event EventHandler? StepForwardRequested;
    public event EventHandler? PreviousKeyframeRequested;
    public event EventHandler? NextKeyframeRequested;
    public event EventHandler? ZoomModeCycleRequested;
    public event EventHandler? FullscreenRequested;
    public event Action<bool>? LoopChanged;
    public event Action<double?>? FpsOverrideChanged;
    public event Action<double>? PlaybackSpeedChanged;
    public event Action<int>? SeekRequested;
    public event Action<string>? OsdRequested;

    public void ConfigureForStream(H264StreamInfo info, double effectiveFps)
    {
        _streamInfo = info;

        int maxFrame = Math.Max(0, info.AccessUnits.Count - 1);
        _isUpdatingSliderFromPlayer = true;
        TimelineSlider.Minimum = 0;
        TimelineSlider.Maximum = maxFrame;
        TimelineSlider.Value = 0;
        _isUpdatingSliderFromPlayer = false;

        bool hasFrames = info.AccessUnits.Count > 0;
        foreach (UIElement control in _streamDependentControls)
        {
            control.IsEnabled = hasFrames;
        }

        _keyframeTickRenderer.Render(KeyframeTicksCanvas, this, info);
        UpdateTimelineLabels(info, 0, effectiveFps);
    }

    public void SetPlayingState(bool isPlaying)
    {
        PlayPauseIcon.Data = isPlaying ? _pauseGeometry : _playGeometry;
    }

    public void UpdateFramePosition(H264StreamInfo? info, int frameIndex, double effectiveFps, string? decodedPicType = null)
    {
        if (!_isDraggingSlider)
        {
            _isUpdatingSliderFromPlayer = true;
            TimelineSlider.Value = frameIndex;
            _isUpdatingSliderFromPlayer = false;
        }

        UpdateTimelineLabels(info, frameIndex, effectiveFps, decodedPicType);
    }

    public void UpdateTimelineLabels(H264StreamInfo? info, int frameIndex, double effectiveFps, string? decodedPicType = null)
    {
        if (info is null || info.AccessUnits.Count == 0)
        {
            TimecodeText.Text = "00:00.000 / 00:00.000";
            FrameCounterText.Text = "Frame 0 / 0";
            CurrentTypeBadge.Visibility = Visibility.Collapsed;
            return;
        }

        double currentSec = MediaMetadataFormatter.FrameToSeconds(frameIndex, effectiveFps);
        double totalSec = MediaMetadataFormatter.FrameToSeconds(info.AccessUnits.Count, effectiveFps);

        TimecodeText.Text = $"{MediaMetadataFormatter.FormatTimecode(currentSec)} / {MediaMetadataFormatter.FormatTimecode(totalSec)}";
        FrameCounterText.Text = $"Frame {frameIndex:N0} / {Math.Max(0, info.AccessUnits.Count - 1):N0}";

        string label = MediaMetadataFormatter.ResolveFrameBadgeLabel(info, frameIndex, decodedPicType);
        CurrentTypeBadge.SetLabel(label);
        CurrentTypeBadge.Visibility = Visibility.Visible;
    }

    public void UpdateZoomLabels(string buttonLabel, string statusLabel)
    {
        ZoomModeButton.Content = buttonLabel;
        ZoomStatusText.Text = statusLabel;
    }

    public void ToggleLoop()
    {
        bool loop = !(LoopToggle.IsChecked == true);
        LoopToggle.IsChecked = loop;
        LoopChanged?.Invoke(loop);
    }

    public void AdjustSpeedStep(int delta)
    {
        int next = Math.Clamp(SpeedComboBox.SelectedIndex + delta, 0, SpeedComboBox.Items.Count - 1);
        if (next != SpeedComboBox.SelectedIndex)
        {
            SpeedComboBox.SelectedIndex = next;
        }
    }

    private bool TryGetSelectedTag(ComboBox comboBox, out string tag)
    {
        if (IsLoaded && comboBox.SelectedItem is ComboBoxItem { Tag: string value })
        {
            tag = value;
            return true;
        }

        tag = string.Empty;
        return false;
    }

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e) => PlayPauseRequested?.Invoke(this, EventArgs.Empty);

    private void StopButton_Click(object sender, RoutedEventArgs e) => StopRequested?.Invoke(this, EventArgs.Empty);

    private void StepForwardButton_Click(object sender, RoutedEventArgs e) => StepForwardRequested?.Invoke(this, EventArgs.Empty);

    private void StepBackButton_Click(object sender, RoutedEventArgs e) => StepBackwardRequested?.Invoke(this, EventArgs.Empty);

    private void PrevKeyframeButton_Click(object sender, RoutedEventArgs e) => PreviousKeyframeRequested?.Invoke(this, EventArgs.Empty);

    private void NextKeyframeButton_Click(object sender, RoutedEventArgs e) => NextKeyframeRequested?.Invoke(this, EventArgs.Empty);

    private void ZoomModeButton_Click(object sender, RoutedEventArgs e) => ZoomModeCycleRequested?.Invoke(this, EventArgs.Empty);

    private void FullscreenButton_Click(object sender, RoutedEventArgs e) => FullscreenRequested?.Invoke(this, EventArgs.Empty);

    private void LoopToggle_Click(object sender, RoutedEventArgs e) => LoopChanged?.Invoke(LoopToggle.IsChecked == true);

    private void FpsComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryGetSelectedTag(FpsComboBox, out string tag) && ComboBoxSelectionParser.TryParseFpsTag(tag, out double? fpsOverride))
        {
            FpsOverrideChanged?.Invoke(fpsOverride);
        }
    }

    private void SpeedComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryGetSelectedTag(SpeedComboBox, out string tag) && ComboBoxSelectionParser.TryParseSpeedTag(tag, out double speed))
        {
            PlaybackSpeedChanged?.Invoke(speed);
        }
    }

    private void TimelineSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e) => _isDraggingSlider = true;

    private void TimelineSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSlider = false;
        SeekRequested?.Invoke((int)Math.Round(TimelineSlider.Value));
    }

    private void TimelineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdatingSliderFromPlayer || _streamInfo is null)
        {
            return;
        }

        SeekRequested?.Invoke((int)Math.Round(e.NewValue));
    }

    private void KeyframeTicksCanvas_SizeChanged(object sender, SizeChangedEventArgs e) =>
        _keyframeTickRenderer.Render(KeyframeTicksCanvas, this, _streamInfo);

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (MuteButton is null)
        {
            return;
        }

        string osdMessage = _volumeController.ApplyVolume(e.NewValue);
        VolMuteX.Visibility = _volumeController.IsMuted ? Visibility.Visible : Visibility.Collapsed;
        VolWave1.Visibility = _volumeController.ShowWave1 ? Visibility.Visible : Visibility.Collapsed;
        VolWave2.Visibility = _volumeController.ShowWave2 ? Visibility.Visible : Visibility.Collapsed;

        if (IsLoaded)
        {
            OsdRequested?.Invoke(osdMessage);
        }
    }

    private void VolumeSlider_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        VolumeSlider.Value = _volumeController.AdjustByWheelDelta(e.Delta);
        e.Handled = true;
    }

    private void MuteButton_Click(object sender, RoutedEventArgs e)
    {
        VolumeSlider.Value = _volumeController.GetToggleMuteTarget();
    }
}
