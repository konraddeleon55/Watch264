using System.Globalization;

namespace Watch264.Presentation.Formatting;

/// <summary>
/// Parses option tag values from playback ComboBoxes (FPS override and playback speed).
/// </summary>
public static class ComboBoxSelectionParser
{
    public const string AutoTag = "auto";

    public static bool TryParseFpsTag(string? tag, out double? fpsOverride)
    {
        fpsOverride = null;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        if (string.Equals(tag, AutoTag, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (double.TryParse(tag, CultureInfo.InvariantCulture, out double parsed)
            && !double.IsNaN(parsed)
            && !double.IsInfinity(parsed)
            && parsed > 0)
        {
            fpsOverride = parsed;
            return true;
        }

        return false;
    }

    public static bool TryParseSpeedTag(string? tag, out double speed)
    {
        speed = 0;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        if (double.TryParse(tag, CultureInfo.InvariantCulture, out double parsed)
            && !double.IsNaN(parsed)
            && !double.IsInfinity(parsed)
            && parsed > 0)
        {
            speed = parsed;
            return true;
        }

        return false;
    }
}
