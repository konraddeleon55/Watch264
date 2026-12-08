namespace Watch264.Domain.Parsing;

/// <summary>
/// Pure frame and keyframe navigation calculations.
/// </summary>
public static class KeyframeNavigator
{
    public static int FindPrecedingKeyframe(IReadOnlyList<int> keyframes, int targetFrameIndex)
    {
        if (keyframes.Count == 0)
        {
            return 0;
        }

        int lo = 0;
        int hi = keyframes.Count - 1;
        int best = keyframes[0];

        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int kf = keyframes[mid];
            if (kf <= targetFrameIndex)
            {
                best = kf;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return best <= targetFrameIndex ? best : 0;
    }

    public static int? FindNextKeyframe(IReadOnlyList<int> keyframes, int currentFrameIndex)
    {
        int lo = 0;
        int hi = keyframes.Count - 1;
        int? best = null;

        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int kf = keyframes[mid];
            if (kf > currentFrameIndex)
            {
                best = kf;
                hi = mid - 1;
            }
            else
            {
                lo = mid + 1;
            }
        }

        return best;
    }

    public static int FindPreviousKeyframe(IReadOnlyList<int> keyframes, int currentFrameIndex)
    {
        int lo = 0;
        int hi = keyframes.Count - 1;
        int best = 0;

        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int kf = keyframes[mid];
            if (kf < currentFrameIndex)
            {
                best = kf;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return best;
    }

    public static int CalculateTimeJumpTarget(
        int currentFrameIndex,
        double deltaSeconds,
        double effectiveFps,
        int totalFrames)
    {
        if (totalFrames <= 0)
        {
            return 0;
        }

        int deltaFrames = (int)Math.Round(deltaSeconds * effectiveFps);
        return Math.Clamp(currentFrameIndex + deltaFrames, 0, totalFrames - 1);
    }
}
