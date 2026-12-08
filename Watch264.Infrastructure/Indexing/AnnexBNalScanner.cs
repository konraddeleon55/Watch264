using System.Buffers;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;

namespace Watch264.Infrastructure.Indexing;

internal readonly record struct ScannedNal(
    long StartCodeOffset,
    int StartCodeLength,
    bool HasHeader,
    byte NalHeader,
    H264NalUnitType NalType,
    uint FirstMbInSlice,
    H264SliceType SliceType,
    byte ParsedSliceHeaderBytes);

internal sealed class AnnexBNalScanner
{
    public const int DefaultChunkSize = 2 * 1024 * 1024; // 2 MB chunks for fast I/O-to-CPU overlap
    public const int SequentialStreamBufferSize = 1024 * 1024; // 1 MB OS sequential read-ahead buffer
    public const int MaxSliceHeaderInspectBytes = 31;    // 1-byte NAL header + up to 31 slice header bytes = 32
    private const int TailReadPadding = 64;              // 3-byte start-code overlap + 1 header + 31 slice bytes + margin
    private static ReadOnlySpan<byte> TwoZeroBytes => [0x00, 0x00];

    private readonly int _chunkSize;

    public AnnexBNalScanner(int chunkSize = DefaultChunkSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 64);
        _chunkSize = chunkSize;
    }

    private readonly record struct ChunkWork(
        int ChunkIndex,
        long ChunkStart,
        byte[] Buffer,
        int PrimaryLength,
        int ActualLength);

    /// <summary>
    /// Pipelines a single sequential <see cref="FileStream"/> reader (<see cref="FileOptions.SequentialScan"/>)
    /// into parallel CPU scanner workers via a bounded <see cref="Channel{T}"/>, combining sequential
    /// OS read-ahead (optimal for HDD/USB/network and NVMe) with multi-core SIMD scanning and slice parsing.
    /// </summary>
    public List<ScannedNal>[] ScanChunks(
        FileStream fileStream,
        long fileLength,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        if (fileLength < 4)
        {
            return [];
        }

        int chunkCount = checked((int)((fileLength + _chunkSize - 1) / _chunkSize));
        var chunkResults = new List<ScannedNal>[chunkCount];
        int rentedBufferSize = _chunkSize + TailReadPadding;

        if (chunkCount == 1 || Environment.ProcessorCount <= 1)
        {
            ScanSequentialSingleThreaded(fileStream, fileLength, chunkCount, rentedBufferSize, chunkResults, progress, cancellationToken);
            return chunkResults;
        }

        ScanSequentialProducerParallelWorkers(fileStream, fileLength, chunkCount, rentedBufferSize, chunkResults, progress, cancellationToken);
        return chunkResults;
    }

    private void ScanSequentialSingleThreaded(
        FileStream fileStream,
        long fileLength,
        int chunkCount,
        int rentedBufferSize,
        List<ScannedNal>[] chunkResults,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        byte[] currentBuffer = ArrayPool<byte>.Shared.Rent(rentedBufferSize);
        byte[] nextBuffer = ArrayPool<byte>.Shared.Rent(rentedBufferSize);
        try
        {
            long totalBytesScanned = 0;
            long lastReportedPercent = -1;
            object progressLock = new();

            int currentLen = fileStream.ReadAtLeast(currentBuffer.AsSpan(0, _chunkSize), _chunkSize, throwOnEndOfStream: false);
            long currentOffset = 0;
            int chunkIndex = 0;

            while (currentLen > 0 && chunkIndex < chunkCount)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int nextLen = fileStream.ReadAtLeast(nextBuffer.AsSpan(0, _chunkSize), _chunkSize, throwOnEndOfStream: false);
                int tailLen = Math.Min(TailReadPadding, nextLen);
                if (tailLen > 0)
                {
                    Buffer.BlockCopy(nextBuffer, 0, currentBuffer, currentLen, tailLen);
                }

                chunkResults[chunkIndex] = ScanBuffer(
                    currentBuffer,
                    currentOffset,
                    primaryLen: currentLen,
                    actualRead: currentLen + tailLen,
                    fileLength,
                    progress,
                    progressLock,
                    ref totalBytesScanned,
                    ref lastReportedPercent,
                    cancellationToken);

                currentOffset += currentLen;
                currentLen = nextLen;
                chunkIndex++;
                (currentBuffer, nextBuffer) = (nextBuffer, currentBuffer);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(currentBuffer);
            ArrayPool<byte>.Shared.Return(nextBuffer);
        }
    }

    private void ScanSequentialProducerParallelWorkers(
        FileStream fileStream,
        long fileLength,
        int chunkCount,
        int rentedBufferSize,
        List<ScannedNal>[] chunkResults,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        int workerCount = Math.Min(chunkCount, Environment.ProcessorCount);
        int channelCapacity = Math.Clamp(workerCount * 2, 4, 16);
        var channel = Channel.CreateBounded<ChunkWork>(new BoundedChannelOptions(channelCapacity)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });

        long sharedBytesScanned = 0;
        long sharedLastPercent = -1;
        object sharedProgressLock = new();

        Task[] workers = new Task[workerCount];
        for (int w = 0; w < workerCount; w++)
        {
            workers[w] = Task.Run(async () =>
            {
                await foreach (ChunkWork work in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
                {
                    try
                    {
                        chunkResults[work.ChunkIndex] = ScanBuffer(
                            work.Buffer,
                            work.ChunkStart,
                            work.PrimaryLength,
                            work.ActualLength,
                            fileLength,
                            progress,
                            sharedProgressLock,
                            ref sharedBytesScanned,
                            ref sharedLastPercent,
                            cancellationToken);
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(work.Buffer);
                    }
                }
            }, cancellationToken);
        }

        byte[]? pendingBuffer = null;
        int pendingLen = 0;
        long pendingStart = 0;
        int pendingIndex = 0;
        Exception? producerError = null;

        try
        {
            long offset = 0;
            int chunkIndex = 0;

            while (chunkIndex < chunkCount)
            {
                cancellationToken.ThrowIfCancellationRequested();

                byte[] nextBuffer = ArrayPool<byte>.Shared.Rent(rentedBufferSize);
                int nextLen;
                try
                {
                    nextLen = fileStream.ReadAtLeast(nextBuffer.AsSpan(0, _chunkSize), _chunkSize, throwOnEndOfStream: false);
                }
                catch
                {
                    ArrayPool<byte>.Shared.Return(nextBuffer);
                    throw;
                }

                if (nextLen == 0)
                {
                    ArrayPool<byte>.Shared.Return(nextBuffer);
                    break;
                }

                if (pendingBuffer is not null)
                {
                    int tailLen = Math.Min(TailReadPadding, nextLen);
                    if (tailLen > 0)
                    {
                        Buffer.BlockCopy(nextBuffer, 0, pendingBuffer, pendingLen, tailLen);
                    }

                    var work = new ChunkWork(pendingIndex, pendingStart, pendingBuffer, pendingLen, pendingLen + tailLen);
                    pendingBuffer = null;

                    try
                    {
                        channel.Writer.WriteAsync(work, cancellationToken).AsTask().GetAwaiter().GetResult();
                    }
                    catch
                    {
                        ArrayPool<byte>.Shared.Return(work.Buffer);
                        ArrayPool<byte>.Shared.Return(nextBuffer);
                        throw;
                    }
                }

                pendingBuffer = nextBuffer;
                pendingLen = nextLen;
                pendingStart = offset;
                pendingIndex = chunkIndex;

                offset += nextLen;
                chunkIndex++;
            }

            if (pendingBuffer is not null)
            {
                var finalWork = new ChunkWork(pendingIndex, pendingStart, pendingBuffer, pendingLen, pendingLen);
                pendingBuffer = null;

                try
                {
                    channel.Writer.WriteAsync(finalWork, cancellationToken).AsTask().GetAwaiter().GetResult();
                }
                catch
                {
                    ArrayPool<byte>.Shared.Return(finalWork.Buffer);
                    throw;
                }
            }
        }
        catch (Exception ex)
        {
            producerError = ex;
        }
        finally
        {
            if (pendingBuffer is not null)
            {
                ArrayPool<byte>.Shared.Return(pendingBuffer);
            }

            channel.Writer.TryComplete(producerError);
        }

        try
        {
            Task.WhenAll(workers).GetAwaiter().GetResult();
        }
        finally
        {
            while (channel.Reader.TryRead(out ChunkWork leftover))
            {
                ArrayPool<byte>.Shared.Return(leftover.Buffer);
            }
        }

        if (producerError is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(producerError).Throw();
        }
    }

    private static List<ScannedNal> ScanBuffer(
        byte[] buffer,
        long chunkStart,
        int primaryLen,
        int actualRead,
        long fileLength,
        IProgress<double>? progress,
        object progressLock,
        ref long totalBytesScanned,
        ref long lastReportedPercent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ReadOnlySpan<byte> span = buffer.AsSpan(0, actualRead);
        int scanLimit = Math.Min(primaryLen, actualRead);
        // Search window includes +1 byte past scanLimit so a 0x00 0x00 pair starting at scanLimit - 1 is detected.
        int pairSearchLimit = Math.Min(scanLimit + 1, actualRead);

        var nals = new List<ScannedNal>(capacity: Math.Max(8, primaryLen / 8192));
        int i = 0;
        while (i < scanLimit)
        {
            int relZeroPair = span.Slice(i, pairSearchLimit - i).IndexOf(TwoZeroBytes);
            if (relZeroPair < 0)
            {
                break;
            }

            i += relZeroPair;
            if (i >= scanLimit)
            {
                break;
            }

            int scLen = AnnexBStartCodeMatcher.MatchStartCode(span, i, actualRead);
            if (scLen > 0)
            {
                int headerPos = i + scLen;
                if (headerPos < actualRead)
                {
                    byte nalHeader = span[headerPos];
                    var nalType = (H264NalUnitType)(nalHeader & 0x1F);
                    uint firstMb = 0;
                    H264SliceType sliceType = H264SliceType.Unknown;
                    byte parsedSliceBytes = 0;

                    if (nalType is H264NalUnitType.NonIdrSlice or H264NalUnitType.IdrSlice)
                    {
                        int payloadStart = headerPos + 1;
                        int availableSliceBytes = Math.Min(MaxSliceHeaderInspectBytes, actualRead - payloadStart);
                        if (availableSliceBytes > 0)
                        {
                            (firstMb, sliceType) = H264SliceHeaderParser.ParsePrefix(span.Slice(payloadStart, availableSliceBytes));
                            parsedSliceBytes = (byte)availableSliceBytes;
                        }
                        else
                        {
                            (firstMb, sliceType) = H264SliceHeaderParser.ParsePrefix(ReadOnlySpan<byte>.Empty);
                        }
                    }

                    nals.Add(new ScannedNal(
                        chunkStart + i,
                        scLen,
                        HasHeader: true,
                        nalHeader,
                        nalType,
                        firstMb,
                        sliceType,
                        parsedSliceBytes));
                }
                else
                {
                    nals.Add(new ScannedNal(
                        chunkStart + i,
                        scLen,
                        HasHeader: false,
                        NalHeader: 0,
                        NalType: default,
                        FirstMbInSlice: 0,
                        SliceType: H264SliceType.Unknown,
                        ParsedSliceHeaderBytes: 0));
                }

                i += scLen;
            }
            else
            {
                i++;
            }
        }

        if (progress is not null && fileLength > 0)
        {
            long scanned = Interlocked.Add(ref totalBytesScanned, primaryLen);
            long pct = (scanned * 100) / fileLength;
            if (pct > Volatile.Read(ref lastReportedPercent))
            {
                lock (progressLock)
                {
                    if (pct > lastReportedPercent)
                    {
                        lastReportedPercent = pct;
                        progress.Report(Math.Clamp(pct / 100.0, 0.0, 0.99));
                    }
                }
            }
        }

        return nals;
    }

    internal static int ReadAtLeastAtOffset(SafeFileHandle fileHandle, Span<byte> destination, long fileOffset)
    {
        int totalRead = 0;
        while (totalRead < destination.Length)
        {
            int read = RandomAccess.Read(fileHandle, destination[totalRead..], fileOffset + totalRead);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }
}
