using Watch264.Domain.Entities;

namespace Watch264.Domain.Parsing;

/// <summary>
/// Parses ISO/IEC 14496-10 (H.264) Sequence Parameter Set (SPS) NAL units.
/// </summary>
public interface IH264SpsParser
{
    H264SpsInfo? Parse(ReadOnlySpan<byte> nalUnitBytes);
}
