using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;

namespace Watch264.Infrastructure.Decoding;

public sealed class H264DecoderSessionFactory : IH264DecoderSessionFactory
{
    public IH264DecoderSession Create(H264StreamInfo streamInfo) => new H264DecoderSession(streamInfo);
}
