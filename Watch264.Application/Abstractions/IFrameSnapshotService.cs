using Watch264.Domain.Entities;

namespace Watch264.Application.Abstractions;

public interface IFrameSnapshotService
{
    void SavePng(DecodedVideoFrame frame, string outputPath);
}
