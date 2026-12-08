using System.Globalization;
using Sdcb.FFmpeg.Codecs;
using Sdcb.FFmpeg.Formats;
using Sdcb.FFmpeg.Raw;
using Sdcb.FFmpeg.Utils;
using Watch264.Application.Abstractions;

namespace Watch264.Infrastructure.Export;

/// <summary>
/// Losslessly remuxes a raw Annex B (.264) bitstream into a standard .mp4 container
/// without re-encoding video frames.
/// </summary>
public sealed class Mp4Exporter : IMp4Exporter
{
    internal const int MuxTimeBase = 90000;

    public void ExportToMp4(
        string inputPath,
        string outputPath,
        double fps,
        int expectedTotalFrames = 0,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (fps is <= 0 or > 240)
        {
            fps = 30.0;
        }

        bool succeeded = false;
        try
        {
            using var inputOptions = new MediaDictionary();
            inputOptions["framerate"] = fps.ToString("0.###", CultureInfo.InvariantCulture);

            InputFormat? h264Format = InputFormat.FindByShortName("h264");
            using FormatContext inFc = FormatContext.OpenInputUrl(inputPath, h264Format, inputOptions);
            inFc.LoadStreamInfo();

            MediaStream inStream = inFc.GetVideoStream();

            using FormatContext outFc = FormatContext.AllocOutput(formatName: "mp4", fileName: outputPath);
            MediaStream outStream = outFc.NewStream();
            outStream.Codecpar!.CopyFrom(inStream.Codecpar!);
            outStream.Codecpar.CodecTag = 0;

            var outTimeBase = new AVRational(1, MuxTimeBase);
            outStream.TimeBase = outTimeBase;
            outStream.AvgFrameRate = new AVRational((int)Math.Round(fps * 1000.0), 1000);

            using IOContext outIo = IOContext.OpenWrite(outputPath);
            outFc.Pb = outIo;

            using var muxOptions = new MediaDictionary();
            muxOptions["movflags"] = "+faststart";
            outFc.WriteHeader(muxOptions);

            long frameDurationTicks = Math.Max(1, (long)Math.Round((double)MuxTimeBase / fps));
            long packetIndex = 0;
            long lastDts = long.MinValue;

            using var packet = new Packet();
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                CodecResult readResult = inFc.ReadFrame(packet);
                if (readResult != CodecResult.Success)
                {
                    break;
                }

                try
                {
                    if (packet.StreamIndex != inStream.Index)
                    {
                        continue;
                    }

                    NormalizePacketTimestamps(
                        packet,
                        inStream.TimeBase,
                        outTimeBase,
                        frameDurationTicks,
                        packetIndex,
                        ref lastDts);

                    packet.StreamIndex = outStream.Index;
                    packet.Position = -1;

                    outFc.InterleavedWritePacket(packet);
                    packetIndex++;

                    if (progress is not null && expectedTotalFrames > 0)
                    {
                        progress.Report(Math.Clamp((double)packetIndex / expectedTotalFrames, 0.0, 0.99));
                    }
                }
                finally
                {
                    packet.Unref();
                }
            }

            outFc.WriteTrailer();
            outIo.Flush();
            progress?.Report(1.0);
            succeeded = true;
        }
        finally
        {
            if (!succeeded)
            {
                TryDeleteIncompleteFile(outputPath);
            }
        }
    }

    internal static void NormalizePacketTimestamps(
        Packet packet,
        AVRational inputTimeBase,
        AVRational outputTimeBase,
        long frameDurationTicks,
        long packetIndex,
        ref long lastDts)
    {
        if (packet.Dts == ffmpeg.AV_NOPTS_VALUE && packet.Pts == ffmpeg.AV_NOPTS_VALUE)
        {
            long ts = packetIndex * frameDurationTicks;
            packet.Dts = ts;
            packet.Pts = ts;
            packet.Duration = frameDurationTicks;
        }
        else
        {
            if (packet.Dts == ffmpeg.AV_NOPTS_VALUE)
            {
                packet.Dts = packet.Pts;
            }
            else if (packet.Pts == ffmpeg.AV_NOPTS_VALUE)
            {
                packet.Pts = packet.Dts;
            }

            packet.RescaleTimestamp(inputTimeBase, outputTimeBase);
        }

        if (packet.Dts <= lastDts)
        {
            packet.Dts = lastDts + 1;
        }

        if (packet.Pts < packet.Dts)
        {
            packet.Pts = packet.Dts;
        }

        lastDts = packet.Dts;

        if (packet.Duration <= 0)
        {
            packet.Duration = frameDurationTicks;
        }
    }

    private static void TryDeleteIncompleteFile(string outputPath)
    {
        if (!File.Exists(outputPath))
        {
            return;
        }

        try
        {
            File.Delete(outputPath);
        }
        catch
        {
            // Best-effort cleanup of incomplete export.
        }
    }
}
