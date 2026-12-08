namespace Watch264.Domain.Parsing;

/// <summary>
/// Detects H.264 Annex B 3-byte (0x000001) and 4-byte (0x00000001) start codes.
/// </summary>
public static class AnnexBStartCodeMatcher
{
    /// <summary>
    /// Standard 4-byte Annex B NAL unit start code (0x00 0x00 0x00 0x01).
    /// </summary>
    public static ReadOnlySpan<byte> StartCode4 => [0x00, 0x00, 0x00, 0x01];

    public static int MatchStartCode(ReadOnlySpan<byte> buffer, int pos, int validLen)
    {
        if (pos < 0 || pos + 2 >= validLen || validLen > buffer.Length)
        {
            return 0;
        }

        if (buffer[pos] != 0x00 || buffer[pos + 1] != 0x00)
        {
            return 0;
        }

        if (buffer[pos + 2] == 0x01)
        {
            return 3;
        }

        if (pos + 3 < validLen && buffer[pos + 2] == 0x00 && buffer[pos + 3] == 0x01)
        {
            return 4;
        }

        return 0;
    }
}
