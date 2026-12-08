using Watch264.Domain.Parsing;

namespace Watch264.Tests.Domain;

public sealed class BitReaderTests
{
    [Fact]
    public void ReadUE_DecodesUnsignedExpGolombValues()
    {
        // 1 (0), 010 (1), 011 (2), 00100 (3), 00111 (6) -> 1 010 011 00100 00111 = 10100110 01000011 1... = 0xA6, 0x43, 0x80
        byte[] data = [0xA6, 0x43, 0x80];
        var reader = new BitReader(data);

        Assert.Equal(0u, reader.ReadUE());
        Assert.Equal(1u, reader.ReadUE());
        Assert.Equal(2u, reader.ReadUE());
        Assert.Equal(3u, reader.ReadUE());
        Assert.Equal(6u, reader.ReadUE());
    }

    [Fact]
    public void ReadSE_DecodesSignedExpGolombValues()
    {
        // codeNum: 0->0, 1->+1, 2->-1, 3->+2, 4->-2
        // bits: 1 (0), 010 (1), 011 (2), 00100 (3), 00101 (4) -> 10100110 01000010 1... = 0xA6, 0x42, 0x80
        byte[] data = [0xA6, 0x42, 0x80];
        var reader = new BitReader(data);

        Assert.Equal(0, reader.ReadSE());
        Assert.Equal(1, reader.ReadSE());
        Assert.Equal(-1, reader.ReadSE());
        Assert.Equal(2, reader.ReadSE());
        Assert.Equal(-2, reader.ReadSE());
    }

    [Fact]
    public void SkipBits_AdvancesBitPositionAndCapsAtEnd()
    {
        byte[] data = [0b1011_0100, 0b1100_0001];
        var reader = new BitReader(data);

        reader.SkipBits(4);
        Assert.Equal(12, reader.BitsRemaining);
        Assert.Equal(0b0100u, reader.ReadBits(4));
        Assert.Equal(8, reader.BitsRemaining);

        reader.SkipBits(100);
        Assert.Equal(0, reader.BitsRemaining);
        Assert.False(reader.HasBits(1));
    }

    [Fact]
    public void StripEmulationPreventionBytes_Removes03AfterTwoZeroBytes()
    {
        byte[] payload = [0x00, 0x00, 0x03, 0x01, 0x00, 0x00, 0x03, 0x03, 0xAA];
        byte[] stripped = BitReader.StripEmulationPreventionBytes(payload);

        Assert.Equal([0x00, 0x00, 0x01, 0x00, 0x00, 0x03, 0xAA], stripped);
    }
}
