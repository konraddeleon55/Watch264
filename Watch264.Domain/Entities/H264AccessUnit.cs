namespace Watch264.Domain.Entities;

public readonly record struct H264AccessUnit(
    int Index,
    long ByteOffset,
    int ByteLength,
    bool IsKeyframe,
    H264SliceType SliceType,
    int SpsIndex,
    int PpsIndex);
