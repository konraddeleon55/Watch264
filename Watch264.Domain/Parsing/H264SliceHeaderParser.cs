using Watch264.Domain.Entities;

namespace Watch264.Domain.Parsing;

/// <summary>
/// Parses the leading Exp-Golomb fields (first_mb_in_slice and slice_type) of an H.264 slice header.
/// </summary>
public static class H264SliceHeaderParser
{
    public static (uint FirstMbInSlice, H264SliceType SliceType) ParsePrefix(ReadOnlySpan<byte> payloadAfterHeader)
    {
        if (payloadAfterHeader.IsEmpty)
        {
            return (0, H264SliceType.Unknown);
        }

        byte[] rbsp = BitReader.StripEmulationPreventionBytes(payloadAfterHeader, 16);
        if (rbsp.Length == 0)
        {
            return (0, H264SliceType.Unknown);
        }

        var reader = new BitReader(rbsp);
        uint firstMbInSlice = reader.ReadUE();
        uint rawSliceType = reader.ReadUE();
        H264SliceType sliceType = (rawSliceType % 5) switch
        {
            0 => H264SliceType.P,
            1 => H264SliceType.B,
            2 => H264SliceType.I,
            3 => H264SliceType.SP,
            4 => H264SliceType.SI,
            _ => H264SliceType.Unknown
        };

        return (firstMbInSlice, sliceType);
    }
}
