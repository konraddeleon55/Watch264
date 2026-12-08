using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;

namespace Watch264.Tests.Domain;

public sealed class AccessUnitBuilderTests
{
    [Fact]
    public void Build_GroupsParameterSetsAndMultiSliceFramesIntoAccessUnits()
    {
        var builder = new AccessUnitBuilder();

        // AU 0: SPS + PPS + IDR (two slices: firstMb=0, firstMb=40)
        builder.AppendParameterSet(0, 20, currentSpsIndex: 0, currentPpsIndex: -1);
        builder.AppendParameterSet(20, 10, currentSpsIndex: 0, currentPpsIndex: 0);
        builder.AppendVclSlice(30, 50, firstMbInSlice: 0, isIdr: true, H264SliceType.I, currentSpsIndex: 0, currentPpsIndex: 0);
        builder.AppendVclSlice(80, 40, firstMbInSlice: 40, isIdr: true, H264SliceType.I, currentSpsIndex: 0, currentPpsIndex: 0);

        // AU 1: P slice (firstMb=0)
        builder.AppendVclSlice(120, 60, firstMbInSlice: 0, isIdr: false, H264SliceType.P, currentSpsIndex: 0, currentPpsIndex: 0);

        (IReadOnlyList<H264AccessUnit> aus, IReadOnlyList<int> keyframes) = builder.Build();

        Assert.Equal(2, aus.Count);
        Assert.Equal(0, aus[0].ByteOffset);
        Assert.Equal(120, aus[0].ByteLength);
        Assert.True(aus[0].IsKeyframe);
        Assert.Equal(H264SliceType.I, aus[0].SliceType);

        Assert.Equal(120, aus[1].ByteOffset);
        Assert.Equal(60, aus[1].ByteLength);
        Assert.False(aus[1].IsKeyframe);
        Assert.Equal(H264SliceType.P, aus[1].SliceType);

        Assert.Equal([0], keyframes);
    }

    [Fact]
    public void Build_WithoutIdr_FallsBackToISliceAsKeyframe()
    {
        var builder = new AccessUnitBuilder();

        builder.AppendVclSlice(0, 50, firstMbInSlice: 0, isIdr: false, H264SliceType.P, 0, 0);
        builder.AppendVclSlice(50, 70, firstMbInSlice: 0, isIdr: false, H264SliceType.I, 0, 0);
        builder.AppendVclSlice(120, 40, firstMbInSlice: 0, isIdr: false, H264SliceType.B, 0, 0);

        (IReadOnlyList<H264AccessUnit> aus, IReadOnlyList<int> keyframes) = builder.Build();

        Assert.Equal(3, aus.Count);
        Assert.Equal([1], keyframes);
        Assert.False(aus[0].IsKeyframe);
        Assert.True(aus[1].IsKeyframe);
        Assert.False(aus[2].IsKeyframe);
    }

    [Fact]
    public void Build_WithoutIdrOrISlice_FallsBackToFrameZero()
    {
        var builder = new AccessUnitBuilder();

        builder.AppendVclSlice(0, 50, firstMbInSlice: 0, isIdr: false, H264SliceType.P, 0, 0);
        builder.AppendVclSlice(50, 50, firstMbInSlice: 0, isIdr: false, H264SliceType.P, 0, 0);

        (IReadOnlyList<H264AccessUnit> aus, IReadOnlyList<int> keyframes) = builder.Build();

        Assert.Equal([0], keyframes);
        Assert.True(aus[0].IsKeyframe);
        Assert.False(aus[1].IsKeyframe);
    }
}
