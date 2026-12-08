namespace Watch264.Domain.Parsing;

/// <summary>
/// Bit-level reader with H.264 Exp-Golomb decoding and emulation-prevention byte stripping.
/// </summary>
public ref struct BitReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _byteOffset;
    private int _bitOffset; // 0..7, MSB first

    public BitReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _byteOffset = 0;
        _bitOffset = 0;
    }

    public readonly int BitsRemaining =>
        _byteOffset >= _data.Length
            ? 0
            : ((_data.Length - _byteOffset) * 8) - _bitOffset;

    public readonly bool HasBits(int count) => count >= 0 && BitsRemaining >= count;

    public int ReadBit()
    {
        if (_byteOffset >= _data.Length)
        {
            return 0;
        }

        int bit = (_data[_byteOffset] >> (7 - _bitOffset)) & 1;
        _bitOffset++;
        if (_bitOffset == 8)
        {
            _bitOffset = 0;
            _byteOffset++;
        }

        return bit;
    }

    public uint ReadBits(int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        uint value = 0;
        int bitsToRead = Math.Min(count, 32);
        for (int i = 0; i < bitsToRead; i++)
        {
            value = (value << 1) | (uint)ReadBit();
        }

        if (count > 32)
        {
            SkipBits(count - 32);
        }

        return value;
    }

    public void SkipBits(int count)
    {
        if (count <= 0 || _byteOffset >= _data.Length)
        {
            return;
        }

        int totalBits = (_byteOffset * 8) + _bitOffset + count;
        int maxBits = _data.Length * 8;
        if (totalBits >= maxBits)
        {
            _byteOffset = _data.Length;
            _bitOffset = 0;
            return;
        }

        _byteOffset = totalBits / 8;
        _bitOffset = totalBits % 8;
    }

    /// <summary>
    /// Reads an unsigned Exp-Golomb coded integer ue(v).
    /// Returns 0 if malformed or truncated.
    /// </summary>
    public uint ReadUE()
    {
        int leadingZeroBits = 0;
        while (HasBits(1) && ReadBit() == 0)
        {
            leadingZeroBits++;
            if (leadingZeroBits > 31)
            {
                return 0;
            }
        }

        if (leadingZeroBits == 0)
        {
            return 0;
        }

        if (!HasBits(leadingZeroBits))
        {
            SkipBits(BitsRemaining);
            return 0;
        }

        uint suffix = ReadBits(leadingZeroBits);
        return ((1u << leadingZeroBits) - 1u) + suffix;
    }

    /// <summary>
    /// Reads a signed Exp-Golomb coded integer se(v).
    /// </summary>
    public int ReadSE()
    {
        uint codeNum = ReadUE();
        if (codeNum == 0)
        {
            return 0;
        }

        int magnitude = (int)((codeNum + 1) >> 1);
        return (codeNum & 1) == 1 ? magnitude : -magnitude;
    }

    /// <summary>
    /// Removes H.264 Annex B emulation prevention bytes (0x00 0x00 0x03 -> 0x00 0x00)
    /// from a NAL unit payload (after the 1-byte NAL header).
    /// </summary>
    public static byte[] StripEmulationPreventionBytes(ReadOnlySpan<byte> nalPayload, int maxOutputBytes = int.MaxValue)
    {
        if (nalPayload.IsEmpty || maxOutputBytes <= 0)
        {
            return [];
        }

        int capacity = Math.Min(nalPayload.Length, maxOutputBytes);
        byte[] result = new byte[capacity];
        int outIdx = 0;
        int zeroCount = 0;

        for (int i = 0; i < nalPayload.Length && outIdx < maxOutputBytes; i++)
        {
            byte b = nalPayload[i];
            if (zeroCount >= 2 && b == 0x03)
            {
                zeroCount = 0;
                continue;
            }

            result[outIdx++] = b;
            zeroCount = b == 0x00 ? zeroCount + 1 : 0;
        }

        return outIdx == result.Length ? result : result[..outIdx];
    }
}
