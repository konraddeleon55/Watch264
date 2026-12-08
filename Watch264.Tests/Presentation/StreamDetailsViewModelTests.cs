using Watch264.Domain.Entities;
using Watch264.Presentation.ViewModels;

namespace Watch264.Tests.Presentation;

public sealed class StreamDetailsViewModelTests
{
    [Fact]
    public void Update_PopulatesFormattedFieldsAndRaisesPropertyChanged()
    {
        var vm = new StreamDetailsViewModel();
        var changedProps = new List<string?>();
        vm.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        var info = new H264StreamInfo
        {
            FilePath = @"C:\clips\sample.264",
            FileName = "sample.264",
            FileSizeBytes = 2048,
            Sps = new H264SpsInfo
            {
                ProfileIdc = 100,
                ProfileName = "High",
                LevelIdc = 40,
                LevelText = "L4.0",
                Width = 1920,
                Height = 1080,
                ChromaFormatIdc = 1,
                ChromaFormatName = "4:2:0",
                BitDepthLuma = 8,
                BitDepthChroma = 8,
                HasVuiTiming = true,
                VuiFps = 30.0,
                FixedFrameRateFlag = true
            },
            AccessUnits =
            [
                new H264AccessUnit(0, 0, 1024, true, H264SliceType.I, 0, 0),
                new H264AccessUnit(1, 1024, 1024, false, H264SliceType.P, 0, 0)
            ],
            KeyframeIndices = [0],
            HasDetectedFps = true,
            DetectedFps = 30.0,
            AverageGopLength = 2.0
        };

        vm.Update(info, effectiveFps: 30.0);

        Assert.Equal("sample.264", vm.FileName);
        Assert.Equal(@"C:\clips\sample.264", vm.FilePath);
        Assert.Equal("2 KB", vm.FileSize);
        Assert.Equal("1920 × 1080", vm.Resolution);
        Assert.Equal("High L4.0", vm.Profile);
        Assert.Equal("4:2:0 • 8-bit", vm.Chroma);
        Assert.Equal("30 fps (fixed)", vm.VuiFps);
        Assert.Equal("2", vm.TotalFrames);
        Assert.Equal("1", vm.Keyframes);
        Assert.Equal("2 frames", vm.AvgGop);
        Assert.Contains(nameof(StreamDetailsViewModel.FileName), changedProps);
        Assert.Contains(nameof(StreamDetailsViewModel.Resolution), changedProps);
    }

    [Fact]
    public void Update_WithoutSps_ShowsUnknownForSpsFields()
    {
        var vm = new StreamDetailsViewModel();
        var info = new H264StreamInfo
        {
            FilePath = "raw.264",
            FileName = "raw.264",
            FileSizeBytes = 100
        };

        vm.Update(info, effectiveFps: 0);

        Assert.Equal("Unknown", vm.Resolution);
        Assert.Equal("Unknown", vm.Profile);
        Assert.Equal("Unknown", vm.Chroma);
        Assert.Equal("00:00.000", vm.Duration);
        Assert.Equal("—", vm.Bitrate);
    }
}
