using Microsoft.Win32.SafeHandles;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;

namespace Watch264.Infrastructure.Indexing;

/// <summary>
/// Streams an Annex B (.264 / .h264) elementary bitstream in parallel chunks to index every NAL unit,
/// extract SPS/PPS parameter sets, and group slices into displayable Access Units (frames).
/// </summary>
public sealed class H264AnnexBIndexer : IH264StreamIndexer
{
    private readonly IH264SpsParser _spsParser;
    private readonly int _chunkSize;

    public H264AnnexBIndexer(IH264SpsParser spsParser)
        : this(spsParser, AnnexBNalScanner.DefaultChunkSize)
    {
    }

    internal H264AnnexBIndexer(IH264SpsParser spsParser, int chunkSize)
    {
        _spsParser = spsParser ?? throw new ArgumentNullException(nameof(spsParser));
        _chunkSize = chunkSize;
    }

    public H264StreamInfo IndexFile(
        string filePath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException("H.264 bitstream file not found.", filePath);
        }

        long fileLength = fileInfo.Length;
        using var fileStream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            AnnexBNalScanner.SequentialStreamBufferSize,
            FileOptions.SequentialScan);

        var scanner = new AnnexBNalScanner(_chunkSize);
        List<ScannedNal>[] chunkResults = scanner.ScanChunks(fileStream, fileLength, progress, cancellationToken);
        SafeFileHandle fileHandle = fileStream.SafeFileHandle;

        var spsList = new List<byte[]>();
        var ppsList = new List<byte[]>();
        H264SpsInfo? primarySps = null;
        int currentSpsIndex = -1;
        int currentPpsIndex = -1;

        var auBuilder = new AccessUnitBuilder();
        Span<byte> shortSliceBuffer = stackalloc byte[AnnexBNalScanner.MaxSliceHeaderInspectBytes];

        bool hasPrevious = false;
        ScannedNal previous = default;
        long coveredUntil = 0;

        for (int chunkIdx = 0; chunkIdx < chunkResults.Length; chunkIdx++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<ScannedNal>? chunk = chunkResults[chunkIdx];
            if (chunk is null || chunk.Count == 0)
            {
                continue;
            }

            for (int j = 0; j < chunk.Count; j++)
            {
                ScannedNal current = chunk[j];

                // Skip a 3-byte boundary match that was already consumed by the preceding chunk's 4-byte start code.
                if (current.StartCodeOffset < coveredUntil)
                {
                    continue;
                }

                coveredUntil = current.StartCodeOffset + current.StartCodeLength;

                if (hasPrevious)
                {
                    int nalLen = (int)Math.Min(current.StartCodeOffset - previous.StartCodeOffset, int.MaxValue);
                    ProcessNalUnit(
                        fileHandle,
                        previous,
                        nalLen,
                        shortSliceBuffer,
                        spsList,
                        ppsList,
                        auBuilder,
                        ref primarySps,
                        ref currentSpsIndex,
                        ref currentPpsIndex);
                }

                previous = current;
                hasPrevious = true;
            }
        }

        if (hasPrevious && fileLength > previous.StartCodeOffset)
        {
            int finalLen = (int)Math.Min(fileLength - previous.StartCodeOffset, int.MaxValue);
            ProcessNalUnit(
                fileHandle,
                previous,
                finalLen,
                shortSliceBuffer,
                spsList,
                ppsList,
                auBuilder,
                ref primarySps,
                ref currentSpsIndex,
                ref currentPpsIndex);
        }

        (IReadOnlyList<H264AccessUnit> accessUnits, IReadOnlyList<int> keyframeIndices) = auBuilder.Build();
        progress?.Report(1.0);

        bool hasDetectedFps = primarySps is { HasVuiTiming: true, VuiFps: > 0 };
        double detectedFps = hasDetectedFps ? primarySps!.VuiFps : 30.0;
        double avgGop = keyframeIndices.Count > 0
            ? (double)accessUnits.Count / keyframeIndices.Count
            : accessUnits.Count;

        return new H264StreamInfo
        {
            FilePath = filePath,
            FileName = fileInfo.Name,
            FileSizeBytes = fileLength,
            Sps = primarySps,
            SpsList = spsList,
            PpsList = ppsList,
            AccessUnits = accessUnits,
            KeyframeIndices = keyframeIndices,
            HasDetectedFps = hasDetectedFps,
            DetectedFps = detectedFps,
            AverageGopLength = avgGop
        };
    }

    private void ProcessNalUnit(
        SafeFileHandle fileHandle,
        ScannedNal nal,
        int totalLength,
        Span<byte> shortSliceBuffer,
        List<byte[]> spsList,
        List<byte[]> ppsList,
        AccessUnitBuilder auBuilder,
        ref H264SpsInfo? primarySps,
        ref int currentSpsIndex,
        ref int currentPpsIndex)
    {
        int nalPayloadAndHeaderLen = totalLength - nal.StartCodeLength;
        if (nalPayloadAndHeaderLen <= 0 || !nal.HasHeader)
        {
            return;
        }

        switch (nal.NalType)
        {
            case H264NalUnitType.Sps:
            case H264NalUnitType.Pps:
            {
                byte[] paramData = ReadParameterSetNal(
                    fileHandle,
                    nal.StartCodeOffset + nal.StartCodeLength,
                    nal.NalHeader,
                    nalPayloadAndHeaderLen);
                if (nal.NalType == H264NalUnitType.Sps)
                {
                    currentSpsIndex = GetOrAddParameterSet(spsList, paramData);
                    primarySps ??= _spsParser.Parse(paramData);
                }
                else
                {
                    currentPpsIndex = GetOrAddParameterSet(ppsList, paramData);
                }

                auBuilder.AppendParameterSet(nal.StartCodeOffset, totalLength, currentSpsIndex, currentPpsIndex);
                break;
            }

            case H264NalUnitType.Sei:
            case H264NalUnitType.Aud:
                auBuilder.AppendMetadataNal(nal.StartCodeOffset, totalLength, currentSpsIndex, currentPpsIndex);
                break;

            case H264NalUnitType.NonIdrSlice:
            case H264NalUnitType.IdrSlice:
            {
                uint firstMbInSlice = nal.FirstMbInSlice;
                H264SliceType sliceType = nal.SliceType;

                // Exact-boundary fallback when a very short slice (< 32 bytes) was pre-parsed with bytes past its end.
                int exactHeaderExtra = Math.Min(nalPayloadAndHeaderLen - 1, AnnexBNalScanner.MaxSliceHeaderInspectBytes);
                if (nal.ParsedSliceHeaderBytes > exactHeaderExtra)
                {
                    if (exactHeaderExtra > 0)
                    {
                        Span<byte> sliceSpan = shortSliceBuffer[..exactHeaderExtra];
                        AnnexBNalScanner.ReadAtLeastAtOffset(
                            fileHandle,
                            sliceSpan,
                            nal.StartCodeOffset + nal.StartCodeLength + 1);
                        (firstMbInSlice, sliceType) = H264SliceHeaderParser.ParsePrefix(sliceSpan);
                    }
                    else
                    {
                        (firstMbInSlice, sliceType) = H264SliceHeaderParser.ParsePrefix(ReadOnlySpan<byte>.Empty);
                    }
                }

                auBuilder.AppendVclSlice(
                    nal.StartCodeOffset,
                    totalLength,
                    firstMbInSlice,
                    isIdr: nal.NalType == H264NalUnitType.IdrSlice,
                    sliceType,
                    currentSpsIndex,
                    currentPpsIndex);
                break;
            }

            default:
                auBuilder.AppendOtherNal(nal.StartCodeOffset, totalLength);
                break;
        }
    }

    private static byte[] ReadParameterSetNal(
        SafeFileHandle fileHandle,
        long nalHeaderOffset,
        byte nalHeader,
        int nalPayloadAndHeaderLen)
    {
        int paramLen = Math.Min(nalPayloadAndHeaderLen, 4096);
        ReadOnlySpan<byte> startCode = AnnexBStartCodeMatcher.StartCode4;
        byte[] paramData = new byte[startCode.Length + paramLen];
        startCode.CopyTo(paramData);
        paramData[startCode.Length] = nalHeader;
        if (paramLen > 1)
        {
            int extraLen = paramLen - 1;
            AnnexBNalScanner.ReadAtLeastAtOffset(
                fileHandle,
                paramData.AsSpan(startCode.Length + 1, extraLen),
                nalHeaderOffset + 1);
        }

        return paramData;
    }

    private static int GetOrAddParameterSet(List<byte[]> list, byte[] candidate)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].AsSpan().SequenceEqual(candidate))
            {
                return i;
            }
        }

        list.Add(candidate);
        return list.Count - 1;
    }
}
