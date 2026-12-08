using Watch264.Presentation.Models;

namespace Watch264.Presentation.Formatting;

/// <summary>
/// Formats <see cref="KeyframeListItem"/> collections for the Inspector keyframes list,
/// using parallel formatting and background execution for large streams.
/// </summary>
public static class KeyframeListBuilder
{
    internal const int ParallelThreshold = 1024;

    public static KeyframeListItem[] Build(
        IReadOnlyList<int> keyframeIndices,
        double effectiveFps,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyframeIndices);

        int count = keyframeIndices.Count;
        if (count == 0)
        {
            return [];
        }

        var items = new KeyframeListItem[count];

        if (count >= ParallelThreshold && Environment.ProcessorCount > 1)
        {
            Parallel.For(
                0,
                count,
                new ParallelOptions { CancellationToken = cancellationToken },
                i => items[i] = FormatItem(keyframeIndices[i], effectiveFps));
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                items[i] = FormatItem(keyframeIndices[i], effectiveFps);
            }
        }

        return items;
    }

    public static Task<KeyframeListItem[]> BuildAsync(
        IReadOnlyList<int> keyframeIndices,
        double effectiveFps,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyframeIndices);

        if (keyframeIndices.Count < ParallelThreshold)
        {
            return Task.FromResult(Build(keyframeIndices, effectiveFps, cancellationToken));
        }

        return Task.Run(() => Build(keyframeIndices, effectiveFps, cancellationToken), cancellationToken);
    }

    private static KeyframeListItem FormatItem(int kfIdx, double effectiveFps)
    {
        double sec = MediaMetadataFormatter.FrameToSeconds(kfIdx, effectiveFps);
        return new KeyframeListItem(kfIdx, $"Frame #{kfIdx:N0}   •   {MediaMetadataFormatter.FormatTimecode(sec)}");
    }
}
