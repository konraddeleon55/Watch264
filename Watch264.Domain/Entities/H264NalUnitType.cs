namespace Watch264.Domain.Entities;

/// <summary>
/// Standard ISO/IEC 14496-10 (H.264) NAL unit types used during bitstream indexing and parsing.
/// </summary>
public enum H264NalUnitType : byte
{
    NonIdrSlice = 1,
    IdrSlice = 5,
    Sei = 6,
    Sps = 7,
    Pps = 8,
    Aud = 9
}
