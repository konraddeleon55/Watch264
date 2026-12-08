using Sdcb.FFmpeg.Codecs;
using Sdcb.FFmpeg.Raw;
using Sdcb.FFmpeg.Utils;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;

namespace Watch264.Infrastructure.Decoding;

/// <summary>
/// Thread-safe, frame-accurate H.264 Annex B decoder session powered by FFmpeg (Sdcb.FFmpeg).
/// </summary>
public sealed unsafe class H264DecoderSession : IH264DecoderSession
{
    private const int ReadStreamBufferSize = 512 * 1024; // 512 KB sequential read-ahead buffer

    private readonly H264StreamInfo _streamInfo;
    private readonly FileStream _fileStream;
    private readonly CodecContext _decoder;
    private readonly BgraFrameConverter _bgraConverter;
    private readonly Frame _rawFrame;
    private readonly Frame _seekFallbackFrame;
    private readonly Packet _packet;
    private readonly Queue<DecodedVideoFrame> _pendingFrames = new();
    private readonly object _syncLock = new();

    private byte[] _ioBuffer = new byte[256 * 1024];
    private int _nextFeedAuIndex;
    private int _nextEmitFrameIndex;
    private bool _draining;
    private bool _needHeaderInjection = true;
    private bool _hasSeekFallback;
    private int _seekFallbackFrameIndex = -1;
    private bool _disposed;

    public H264DecoderSession(H264StreamInfo streamInfo)
    {
        _streamInfo = streamInfo ?? throw new ArgumentNullException(nameof(streamInfo));

        _fileStream = new FileStream(
            streamInfo.FilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            ReadStreamBufferSize,
            FileOptions.SequentialScan);

        Codec codec = Codec.FindDecoderById(AVCodecID.H264);
        _decoder = new CodecContext(codec)
        {
            ThreadCount = 1
        };
        _decoder.Open(codec);

        _bgraConverter = new BgraFrameConverter();
        _rawFrame = new Frame();
        _seekFallbackFrame = new Frame();
        _packet = new Packet();
    }

    public H264StreamInfo StreamInfo => _streamInfo;
    public int ActiveThreadType => _decoder.ActiveThreadType;

    public DecodedVideoFrame? DecodeNextFrame()
    {
        lock (_syncLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return DecodeNextFrameInternal(minEmitFrameIndex: 0);
        }
    }

    public DecodedVideoFrame? SeekToFrame(int targetFrameIndex)
    {
        lock (_syncLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_streamInfo.AccessUnits.Count == 0)
            {
                return null;
            }

            int clampedTarget = Math.Clamp(targetFrameIndex, 0, _streamInfo.AccessUnits.Count - 1);
            int keyframeIndex = KeyframeNavigator.FindPrecedingKeyframe(_streamInfo.KeyframeIndices, clampedTarget);

            ReleasePendingFrames();
            ffmpeg.avcodec_flush_buffers((AVCodecContext*)_decoder);

            _nextFeedAuIndex = keyframeIndex;
            _nextEmitFrameIndex = keyframeIndex;
            _draining = false;
            _needHeaderInjection = true;
            _hasSeekFallback = false;
            _seekFallbackFrameIndex = -1;

            try
            {
                // Decode reference frames without running BGRA color conversion or allocating pixel
                // buffers until the target frame is reached.
                DecodedVideoFrame? targetFrame = DecodeNextFrameInternal(minEmitFrameIndex: clampedTarget);
                if (targetFrame is not null)
                {
                    return targetFrame;
                }

                if (_hasSeekFallback)
                {
                    return _bgraConverter.Convert(_seekFallbackFrame, _seekFallbackFrameIndex);
                }

                return null;
            }
            finally
            {
                if (_hasSeekFallback)
                {
                    _seekFallbackFrame.Unref();
                    _hasSeekFallback = false;
                }
            }
        }
    }

    private DecodedVideoFrame? DecodeNextFrameInternal(int minEmitFrameIndex)
    {
        if (_pendingFrames.Count > 0)
        {
            return _pendingFrames.Dequeue();
        }

        while (_pendingFrames.Count == 0)
        {
            if (!_draining && _nextFeedAuIndex < _streamInfo.AccessUnits.Count)
            {
                H264AccessUnit au = _streamInfo.AccessUnits[_nextFeedAuIndex++];
                SendAccessUnitPacket(au);
                DrainDecoderFrames(minEmitFrameIndex);
            }
            else if (!_draining)
            {
                _draining = true;
                try
                {
                    _decoder.SendPacket(null!);
                }
                catch
                {
                    // Ignore drain errors on malformed trailing bitstreams.
                }

                DrainDecoderFrames(minEmitFrameIndex);
                if (_pendingFrames.Count == 0)
                {
                    return null;
                }
            }
            else
            {
                return null;
            }
        }

        return _pendingFrames.Dequeue();
    }

    private void SendAccessUnitPacket(H264AccessUnit au)
    {
        byte[]? spsBytes = null;
        byte[]? ppsBytes = null;
        int headerLen = 0;

        if (_needHeaderInjection)
        {
            if (au.SpsIndex >= 0 && au.SpsIndex < _streamInfo.SpsList.Count)
            {
                spsBytes = _streamInfo.SpsList[au.SpsIndex];
                headerLen += spsBytes.Length;
            }

            if (au.PpsIndex >= 0 && au.PpsIndex < _streamInfo.PpsList.Count)
            {
                ppsBytes = _streamInfo.PpsList[au.PpsIndex];
                headerLen += ppsBytes.Length;
            }

            _needHeaderInjection = false;
        }

        int totalBytes = checked(headerLen + au.ByteLength);
        if (_ioBuffer.Length < totalBytes)
        {
            _ioBuffer = new byte[Math.Max(totalBytes, _ioBuffer.Length * 2)];
        }

        int offset = 0;
        if (spsBytes is not null)
        {
            Buffer.BlockCopy(spsBytes, 0, _ioBuffer, offset, spsBytes.Length);
            offset += spsBytes.Length;
        }

        if (ppsBytes is not null)
        {
            Buffer.BlockCopy(ppsBytes, 0, _ioBuffer, offset, ppsBytes.Length);
            offset += ppsBytes.Length;
        }

        if (_fileStream.Position != au.ByteOffset)
        {
            _fileStream.Position = au.ByteOffset;
        }

        offset += _fileStream.ReadAtLeast(_ioBuffer.AsSpan(offset, au.ByteLength), au.ByteLength, throwOnEndOfStream: false);

        int actualLength = offset;
        if (actualLength <= 0)
        {
            return;
        }

        AVPacket* rawPacket = (AVPacket*)_packet;
        int allocResult = ffmpeg.av_new_packet(rawPacket, actualLength);
        if (allocResult < 0)
        {
            throw new OutOfMemoryException($"Failed to allocate FFmpeg AVPacket ({actualLength} bytes).");
        }

        try
        {
            fixed (byte* srcPtr = _ioBuffer)
            {
                Buffer.MemoryCopy(srcPtr, rawPacket->data, actualLength, actualLength);
            }

            _decoder.SendPacket(_packet);
        }
        catch
        {
            // Skip malformed packet without crashing the player.
        }
        finally
        {
            _packet.Unref();
        }
    }

    private void DrainDecoderFrames(int minEmitFrameIndex)
    {
        while (true)
        {
            CodecResult result;
            try
            {
                result = _decoder.ReceiveFrame(_rawFrame);
            }
            catch
            {
                break;
            }

            if (result != CodecResult.Success)
            {
                break;
            }

            int frameIndex = _nextEmitFrameIndex++;
            if (frameIndex < minEmitFrameIndex)
            {
                // Skip YUV->BGRA conversion and buffer allocation for discarded intermediate seek frames;
                // retain only the latest raw reference in case the stream ends before reaching target.
                ffmpeg.av_frame_unref((AVFrame*)_seekFallbackFrame);
                ffmpeg.av_frame_move_ref((AVFrame*)_seekFallbackFrame, (AVFrame*)_rawFrame);
                _hasSeekFallback = true;
                _seekFallbackFrameIndex = frameIndex;
                continue;
            }

            try
            {
                DecodedVideoFrame converted = _bgraConverter.Convert(_rawFrame, frameIndex);
                _pendingFrames.Enqueue(converted);

                if (_hasSeekFallback)
                {
                    _seekFallbackFrame.Unref();
                    _hasSeekFallback = false;
                }
            }
            catch
            {
                // Skip malformed or unconvertible frame without crashing the decoder thread.
            }
            finally
            {
                _rawFrame.Unref();
            }
        }
    }

    private void ReleasePendingFrames()
    {
        while (_pendingFrames.Count > 0)
        {
            _pendingFrames.Dequeue().ReleaseBuffer();
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ReleasePendingFrames();
            _bgraConverter.Dispose();
            _seekFallbackFrame.Dispose();
            _rawFrame.Dispose();
            _packet.Dispose();
            _decoder.Dispose();
            _fileStream.Dispose();
        }
    }
}
