using Watch264.Domain.Entities;

namespace Watch264.Application.Abstractions;

public interface IH264DecoderSessionFactory
{
    IH264DecoderSession Create(H264StreamInfo streamInfo);
}
