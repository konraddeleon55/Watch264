using Watch264.Presentation.Formatting;
using Watch264.Presentation.Models;

namespace Watch264.Tests.Presentation;

public sealed class KeyframeListBuilderTests
{
    [Fact]
    public void Build_EmptyList_ReturnsEmpty()
    {
        Assert.Empty(KeyframeListBuilder.Build([], 30.0));
    }

    [Fact]
    public async Task BuildAndBuildAsync_LargeParallelList_PreservesOrderAndFormatting()
    {
        int[] indices = Enumerable.Range(0, 3000).Select(i => i * 30).ToArray();

        KeyframeListItem[] syncItems = KeyframeListBuilder.Build(indices, 30.0);
        KeyframeListItem[] asyncItems = await KeyframeListBuilder.BuildAsync(indices, 30.0);

        Assert.Equal(indices.Length, syncItems.Length);
        Assert.Equal(syncItems, asyncItems);

        Assert.Equal(new KeyframeListItem(0, "Frame #0   •   00:00.000"), syncItems[0]);
        Assert.Equal(new KeyframeListItem(30, "Frame #30   •   00:01.000"), syncItems[1]);
        Assert.Equal(new KeyframeListItem(2999 * 30, $"Frame #{2999 * 30:N0}   •   {MediaMetadataFormatter.FormatTimecode(2999.0)}"), syncItems[^1]);
    }

    [Fact]
    public void Build_RespectsCancellation()
    {
        int[] indices = Enumerable.Range(0, 2000).ToArray();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => KeyframeListBuilder.Build(indices, 30.0, cts.Token));
    }
}
