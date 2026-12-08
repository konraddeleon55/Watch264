using Watch264.Domain.Entities;

namespace Watch264.Application.Playback;

/// <summary>
/// Thread-safe, generation-guarded bounded lookahead queue of pre-decoded video frames.
/// Ensures smooth frame pacing across decode spikes while releasing pooled pixel buffers on flush.
/// </summary>
internal sealed class FrameLookaheadBuffer
{
    public const int DefaultCapacity = 6;

    private readonly object _lock = new();
    private readonly Queue<DecodedVideoFrame> _frames;
    private readonly int _capacity;

    private long _generation;
    private bool _reachedEndOfStream;

    public FrameLookaheadBuffer(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _frames = new Queue<DecodedVideoFrame>(capacity);
    }

    public int Capacity => _capacity;

    public int Count
    {
        get { lock (_lock) return _frames.Count; }
    }

    public long Generation
    {
        get { lock (_lock) return _generation; }
    }

    public bool NeedsPrefetch
    {
        get { lock (_lock) return !_reachedEndOfStream && _frames.Count < _capacity; }
    }

    public bool TryEnqueue(DecodedVideoFrame frame, long expectedGeneration)
    {
        lock (_lock)
        {
            if (_generation != expectedGeneration || _frames.Count >= _capacity)
            {
                frame.ReleaseBuffer();
                return false;
            }

            _frames.Enqueue(frame);
            return true;
        }
    }

    public void MarkEndOfStream(long expectedGeneration)
    {
        lock (_lock)
        {
            if (_generation == expectedGeneration)
            {
                _reachedEndOfStream = true;
            }
        }
    }

    public void ClearEndOfStream()
    {
        lock (_lock)
        {
            _reachedEndOfStream = false;
        }
    }

    public bool HasFrameOrEndOfStream(out bool hasFrame, out bool isEndOfStream)
    {
        lock (_lock)
        {
            hasFrame = _frames.Count > 0;
            isEndOfStream = !hasFrame && _reachedEndOfStream;
            return hasFrame || isEndOfStream;
        }
    }

    public bool TryDequeue(out DecodedVideoFrame? frame, out bool isEndOfStream)
    {
        lock (_lock)
        {
            if (_frames.Count > 0)
            {
                frame = _frames.Dequeue();
                isEndOfStream = false;
                return true;
            }

            frame = null;
            isEndOfStream = _reachedEndOfStream;
            return false;
        }
    }

    public long Flush()
    {
        lock (_lock)
        {
            _generation++;
            _reachedEndOfStream = false;
            while (_frames.Count > 0)
            {
                _frames.Dequeue().ReleaseBuffer();
            }

            return _generation;
        }
    }
}
