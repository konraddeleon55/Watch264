using Watch264.Domain.Entities;

namespace Watch264.Domain.Parsing;

/// <summary>
/// Groups sequential H.264 NAL units into displayable Access Units (frames)
/// and tracks seekable keyframe indices.
/// </summary>
public sealed class AccessUnitBuilder
{
    private readonly List<H264AccessUnit> _accessUnits = [];
    private readonly List<int> _keyframeIndices = [];

    private bool _auActive;
    private long _auStartOffset;
    private long _auEndOffset;
    private bool _auHasVcl;
    private bool _auIsKeyframe;
    private H264SliceType _auSliceType = H264SliceType.Unknown;
    private int _auSpsIndex = -1;
    private int _auPpsIndex = -1;

    public void AppendParameterSet(long startOffset, int totalLength, int currentSpsIndex, int currentPpsIndex)
    {
        if (_auActive && _auHasVcl)
        {
            FinalizeCurrentAu();
        }

        if (!_auActive)
        {
            StartNewAu(startOffset, currentSpsIndex, currentPpsIndex);
        }
        else
        {
            _auSpsIndex = currentSpsIndex;
            _auPpsIndex = currentPpsIndex;
        }

        _auEndOffset = startOffset + totalLength;
    }

    public void AppendMetadataNal(long startOffset, int totalLength, int currentSpsIndex, int currentPpsIndex)
    {
        if (_auActive && _auHasVcl)
        {
            FinalizeCurrentAu();
        }

        if (!_auActive)
        {
            StartNewAu(startOffset, currentSpsIndex, currentPpsIndex);
        }

        _auEndOffset = startOffset + totalLength;
    }

    public void AppendVclSlice(
        long startOffset,
        int totalLength,
        uint firstMbInSlice,
        bool isIdr,
        H264SliceType sliceType,
        int currentSpsIndex,
        int currentPpsIndex)
    {
        if (_auActive && _auHasVcl && firstMbInSlice == 0)
        {
            FinalizeCurrentAu();
        }

        if (!_auActive)
        {
            StartNewAu(startOffset, currentSpsIndex, currentPpsIndex);
        }

        _auHasVcl = true;
        _auIsKeyframe |= isIdr;
        if (_auSliceType == H264SliceType.Unknown)
        {
            _auSliceType = sliceType;
        }

        _auSpsIndex = _auSpsIndex >= 0 ? _auSpsIndex : currentSpsIndex;
        _auPpsIndex = _auPpsIndex >= 0 ? _auPpsIndex : currentPpsIndex;
        _auEndOffset = startOffset + totalLength;
    }

    public void AppendOtherNal(long startOffset, int totalLength)
    {
        if (_auActive)
        {
            _auEndOffset = startOffset + totalLength;
        }
    }

    public (IReadOnlyList<H264AccessUnit> AccessUnits, IReadOnlyList<int> KeyframeIndices) Build()
    {
        FinalizeCurrentAu();

        // Fallback for Open-GOP / IDR-less streams: treat I-slices (or frame 0) as seek keyframes.
        if (_keyframeIndices.Count == 0 && _accessUnits.Count > 0)
        {
            for (int i = 0; i < _accessUnits.Count; i++)
            {
                if (_accessUnits[i].SliceType is H264SliceType.I or H264SliceType.SI)
                {
                    _accessUnits[i] = _accessUnits[i] with { IsKeyframe = true };
                    _keyframeIndices.Add(i);
                }
            }

            if (_keyframeIndices.Count == 0)
            {
                _accessUnits[0] = _accessUnits[0] with { IsKeyframe = true };
                _keyframeIndices.Add(0);
            }
        }

        return (_accessUnits, _keyframeIndices);
    }

    private void StartNewAu(long offset, int currentSpsIndex, int currentPpsIndex)
    {
        _auActive = true;
        _auStartOffset = offset;
        _auEndOffset = offset;
        _auHasVcl = false;
        _auIsKeyframe = false;
        _auSliceType = H264SliceType.Unknown;
        _auSpsIndex = currentSpsIndex;
        _auPpsIndex = currentPpsIndex;
    }

    private void FinalizeCurrentAu()
    {
        if (!_auActive || !_auHasVcl)
        {
            _auActive = false;
            return;
        }

        long byteLenLong = _auEndOffset - _auStartOffset;
        if (byteLenLong <= 0)
        {
            _auActive = false;
            return;
        }

        int index = _accessUnits.Count;
        int byteLength = (int)Math.Min(byteLenLong, int.MaxValue);
        _accessUnits.Add(new H264AccessUnit(
            index,
            _auStartOffset,
            byteLength,
            _auIsKeyframe,
            _auSliceType,
            _auSpsIndex,
            _auPpsIndex));

        if (_auIsKeyframe)
        {
            _keyframeIndices.Add(index);
        }

        _auActive = false;
        _auHasVcl = false;
        _auIsKeyframe = false;
        _auSliceType = H264SliceType.Unknown;
    }
}
