using Watch264.Domain.Parsing;

namespace Watch264.Tests.Domain;

public sealed class KeyframeNavigatorTests
{
    private static readonly int[] Keyframes = [0, 30, 60, 90];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(15, 0)]
    [InlineData(30, 30)]
    [InlineData(59, 30)]
    [InlineData(90, 90)]
    [InlineData(120, 90)]
    public void FindPrecedingKeyframe_ReturnsNearestKeyframeAtOrBeforeTarget(int target, int expected)
    {
        Assert.Equal(expected, KeyframeNavigator.FindPrecedingKeyframe(Keyframes, target));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(29, 30)]
    [InlineData(30, 60)]
    [InlineData(89, 90)]
    [InlineData(90, null)]
    public void FindNextKeyframe_ReturnsExpectedResult(int current, int? expected)
    {
        Assert.Equal(expected, KeyframeNavigator.FindNextKeyframe(Keyframes, current));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(15, 0)]
    [InlineData(30, 0)]
    [InlineData(31, 30)]
    [InlineData(90, 60)]
    public void FindPreviousKeyframe_ReturnsExpectedResult(int current, int expected)
    {
        Assert.Equal(expected, KeyframeNavigator.FindPreviousKeyframe(Keyframes, current));
    }

    [Fact]
    public void CalculateTimeJumpTarget_ClampsWithinFrameBounds()
    {
        Assert.Equal(150, KeyframeNavigator.CalculateTimeJumpTarget(0, 5.0, 30.0, 300));
        Assert.Equal(299, KeyframeNavigator.CalculateTimeJumpTarget(250, 5.0, 30.0, 300));
        Assert.Equal(0, KeyframeNavigator.CalculateTimeJumpTarget(20, -5.0, 30.0, 300));
    }
}
