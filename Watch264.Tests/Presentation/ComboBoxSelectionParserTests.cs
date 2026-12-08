using Watch264.Presentation.Formatting;

namespace Watch264.Tests.Presentation;

public sealed class ComboBoxSelectionParserTests
{
    [Theory]
    [InlineData("auto", true, null)]
    [InlineData("AUTO", true, null)]
    [InlineData("24", true, 24.0)]
    [InlineData("29.97", true, 29.97)]
    [InlineData("60", true, 60.0)]
    [InlineData("0", false, null)]
    [InlineData("-30", false, null)]
    [InlineData("NaN", false, null)]
    [InlineData("Infinity", false, null)]
    [InlineData("invalid", false, null)]
    [InlineData("", false, null)]
    [InlineData(null, false, null)]
    public void TryParseFpsTag_ParsesValidAndRejectsInvalid(string? tag, bool expectedResult, double? expectedFps)
    {
        bool ok = ComboBoxSelectionParser.TryParseFpsTag(tag, out double? fpsOverride);

        Assert.Equal(expectedResult, ok);
        Assert.Equal(expectedFps, fpsOverride);
    }

    [Theory]
    [InlineData("0.25", true, 0.25)]
    [InlineData("1.0", true, 1.0)]
    [InlineData("4.0", true, 4.0)]
    [InlineData("0", false, 0.0)]
    [InlineData("-1.5", false, 0.0)]
    [InlineData("NaN", false, 0.0)]
    [InlineData("Infinity", false, 0.0)]
    [InlineData("auto", false, 0.0)]
    [InlineData("", false, 0.0)]
    [InlineData(null, false, 0.0)]
    public void TryParseSpeedTag_ParsesValidAndRejectsInvalid(string? tag, bool expectedResult, double expectedSpeed)
    {
        bool ok = ComboBoxSelectionParser.TryParseSpeedTag(tag, out double speed);

        Assert.Equal(expectedResult, ok);
        Assert.Equal(expectedSpeed, speed);
    }
}
