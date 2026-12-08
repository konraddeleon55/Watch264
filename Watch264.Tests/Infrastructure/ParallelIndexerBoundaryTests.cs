using System.IO;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;
using Watch264.Infrastructure.Indexing;

namespace Watch264.Tests.Infrastructure;

public sealed class ParallelIndexerBoundaryTests : IDisposable
{
    private readonly string _tempDir;

    public ParallelIndexerBoundaryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"Watch264ParIdxTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore transient cleanup locks.
        }
    }

    [Fact]
    public void IndexFile_ChunkBoundariesAcrossEveryStartCodeAlignment_MatchesSingleChunkBitForBit()
    {
        // Craft a synthetic Annex B bitstream containing 4-byte and 3-byte start codes,
        // SPS/PPS, IDR I-slices, P-slices, B-slices, tiny (<32 byte) slices, and a trailing empty start code.
        using var ms = new MemoryStream();
        byte[] sps = [0x00, 0x00, 0x00, 0x01, 0x67, 0x42, 0xC0, 0x1E, 0xD9, 0x00, 0xA0, 0x47, 0xFE, 0xB0, 0x11, 0x00, 0x00, 0x03, 0x00, 0x01, 0x00, 0x00, 0x03, 0x00, 0x3C, 0x8F, 0x16, 0x2E, 0x48];
        byte[] pps = [0x00, 0x00, 0x00, 0x01, 0x68, 0xCE, 0x38, 0x80];

        // Slice payloads: ue(0)=1, slice_type: I=2 (011 -> bits 1_011_0000 = 0xB0), P=0 (1 -> bits 1_1_000000 = 0xC0), B=1 (010 -> bits 1_010_0000 = 0xA0)
        byte[] shortIdr = [0x00, 0x00, 0x00, 0x01, 0x65, 0xB0, 0x11, 0x22];
        byte[] shortP = [0x00, 0x00, 0x01, 0x41, 0xC0, 0x33];
        byte[] shortB = [0x00, 0x00, 0x00, 0x01, 0x41, 0xA0, 0x44, 0x55, 0x66];

        // Place start codes at varying offsets (including exact multiples of 64 +/- 1, 2, 3) by varying filler bytes.
        for (int gop = 0; gop < 40; gop++)
        {
            ms.Write(sps);
            ms.Write(pps);
            ms.Write(shortIdr);
            ms.Write(new byte[(gop % 7) + 1]); // Shift alignments across all offsets

            for (int f = 0; f < 5; f++)
            {
                ms.Write(f % 2 == 0 ? shortP : shortB);
                // Mix short (<32B) and longer (>40B) slices
                int payloadPad = (f == 0) ? 0 : (f * 13) + (gop % 5);
                if (payloadPad > 0)
                {
                    byte[] pad = new byte[payloadPad];
                    Array.Fill(pad, (byte)0x5A);
                    ms.Write(pad);
                }
            }
        }

        // Trailing empty 3-byte start code at EOF
        ms.Write([0x00, 0x00, 0x01]);

        string path = Path.Combine(_tempDir, "boundaries.264");
        File.WriteAllBytes(path, ms.ToArray());

        var spsParser = new H264SpsParser();
        var singleChunkIndexer = new H264AnnexBIndexer(spsParser, chunkSize: 1024 * 1024);
        H264StreamInfo reference = singleChunkIndexer.IndexFile(path);

        Assert.Equal(40 * 6, reference.AccessUnits.Count);
        Assert.Equal(40, reference.KeyframeIndices.Count);

        // Test multiple prime and power-of-two tiny chunk sizes so start codes land on every boundary offset.
        int[] testChunkSizes = [64, 65, 66, 67, 73, 128, 257];
        foreach (int chunkSize in testChunkSizes)
        {
            var reported = new List<double>();
            var progress = new SyncProgress(reported.Add);

            var parallelIndexer = new H264AnnexBIndexer(spsParser, chunkSize);
            H264StreamInfo actual = parallelIndexer.IndexFile(path, progress);

            Assert.Equal(reference.AccessUnits.Count, actual.AccessUnits.Count);
            Assert.Equal(reference.KeyframeIndices, actual.KeyframeIndices);
            Assert.Equal(reference.SpsList.Count, actual.SpsList.Count);
            Assert.Equal(reference.PpsList.Count, actual.PpsList.Count);

            for (int i = 0; i < reference.AccessUnits.Count; i++)
            {
                Assert.Equal(reference.AccessUnits[i], actual.AccessUnits[i]);
            }

            Assert.NotEmpty(reported);
            Assert.Equal(1.0, reported[^1]);
            for (int i = 1; i < reported.Count; i++)
            {
                Assert.True(reported[i] >= reported[i - 1], $"Progress went backwards: {reported[i - 1]} -> {reported[i]}");
            }
        }
    }

    [Fact]
    public void IndexFile_RespectsCancellationToken()
    {
        string path = Path.Combine(_tempDir, "cancel.264");
        File.WriteAllBytes(path, new byte[2048]);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var indexer = new H264AnnexBIndexer(new H264SpsParser(), chunkSize: 128);
        Assert.ThrowsAny<OperationCanceledException>(() => indexer.IndexFile(path, cancellationToken: cts.Token));
    }

    private sealed class SyncProgress(Action<double> onReport) : IProgress<double>
    {
        private readonly object _gate = new();
        public void Report(double value)
        {
            lock (_gate)
            {
                onReport(value);
            }
        }
    }
}
