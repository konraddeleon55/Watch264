namespace Watch264.Application.Abstractions;

public interface IMp4Exporter
{
    void ExportToMp4(
        string inputPath,
        string outputPath,
        double fps,
        int expectedTotalFrames = 0,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
