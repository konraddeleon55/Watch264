using Watch264.Domain.Entities;

namespace Watch264.Application.Abstractions;

public interface IH264StreamIndexer
{
    H264StreamInfo IndexFile(
        string filePath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
