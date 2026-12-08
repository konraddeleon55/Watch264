namespace Watch264.Presentation.Models;

public sealed record KeyframeListItem(int FrameIndex, string DisplayText)
{
    public override string ToString() => DisplayText;
}
