using Watch264.Domain.Entities;

namespace Watch264.Application.Abstractions;

public interface IH264DecoderSession : IDisposable
{
    H264StreamInfo StreamInfo { get; }
    int ActiveThreadType { get; }
    DecodedVideoFrame? DecodeNextFrame();
    DecodedVideoFrame? SeekToFrame(int targetFrameIndex);
}
