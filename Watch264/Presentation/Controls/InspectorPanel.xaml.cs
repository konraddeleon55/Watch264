using System.Windows.Controls;
using Watch264.Domain.Entities;
using Watch264.Presentation.Formatting;
using Watch264.Presentation.Models;
using Watch264.Presentation.ViewModels;

namespace Watch264.Presentation.Controls;

public partial class InspectorPanel : UserControl
{
    private readonly StreamDetailsViewModel _streamDetails = new();
    private CancellationTokenSource? _keyframesCts;
    private bool _isUpdatingKeyframeList;

    public InspectorPanel()
    {
        InitializeComponent();
        StreamDetailsSection.DataContext = _streamDetails;
    }

    public event Action<KeyframeListItem>? KeyframeSelected;

    public StreamDetailsViewModel StreamDetails => _streamDetails;

    public void UpdateStreamDetails(H264StreamInfo info, double effectiveFps)
    {
        _streamDetails.Update(info, effectiveFps);
    }

    public void PopulateKeyframes(H264StreamInfo info, double effectiveFps)
    {
        _keyframesCts?.Cancel();
        _keyframesCts?.Dispose();
        _keyframesCts = null;

        if (info.KeyframeIndices.Count < KeyframeListBuilder.ParallelThreshold)
        {
            ApplyKeyframeItems(KeyframeListBuilder.Build(info.KeyframeIndices, effectiveFps));
            return;
        }

        var cts = new CancellationTokenSource();
        _keyframesCts = cts;
        _ = PopulateKeyframesAsync(info.KeyframeIndices, effectiveFps, cts);
    }

    private async Task PopulateKeyframesAsync(
        IReadOnlyList<int> keyframeIndices,
        double effectiveFps,
        CancellationTokenSource cts)
    {
        try
        {
            KeyframeListItem[] items = await KeyframeListBuilder.BuildAsync(keyframeIndices, effectiveFps, cts.Token);
            if (cts.IsCancellationRequested || !ReferenceEquals(_keyframesCts, cts))
            {
                return;
            }

            ApplyKeyframeItems(items);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer stream load or FPS change.
        }
    }

    private void ApplyKeyframeItems(IReadOnlyList<KeyframeListItem> items)
    {
        _isUpdatingKeyframeList = true;
        KeyframesListBox.ItemsSource = items;
        _isUpdatingKeyframeList = false;
    }

    public void CancelPendingWork()
    {
        _keyframesCts?.Cancel();
        _keyframesCts?.Dispose();
        _keyframesCts = null;
    }

    public void UpdateCurrentFrame(H264StreamInfo? info, int frameIndex, double effectiveFps, string? decodedPicType = null)
    {
        if (info is null || frameIndex < 0 || frameIndex >= info.AccessUnits.Count)
        {
            return;
        }

        H264AccessUnit au = info.AccessUnits[frameIndex];
        double currentSec = MediaMetadataFormatter.FrameToSeconds(frameIndex, effectiveFps);

        FrameIndexRow.Value = $"{frameIndex:N0}";
        FrameTimecodeRow.Value = MediaMetadataFormatter.FormatTimecode(currentSec);
        ByteOffsetRow.Value = $"0x{au.ByteOffset:X8}";
        AuSizeRow.Value = $"{au.ByteLength / 1024.0:0.00} KB ({au.ByteLength:N0} B)";

        string label = MediaMetadataFormatter.ResolveFrameBadgeLabel(info, frameIndex, decodedPicType);
        FrameTypeBadge.SetLabel(label);
    }

    private void KeyframesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingKeyframeList)
        {
            return;
        }

        if (KeyframesListBox.SelectedItem is KeyframeListItem item)
        {
            KeyframeSelected?.Invoke(item);
        }
    }
}
