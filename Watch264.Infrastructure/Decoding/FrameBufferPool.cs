namespace Watch264.Infrastructure.Decoding;

/// <summary>
/// Thread-safe, bounded exact-size pixel buffer pool that eliminates per-frame LOH allocations
/// while preserving exact <c>Width * Height * 4</c> array lengths.
/// </summary>
internal sealed class FrameBufferPool : IDisposable
{
    private readonly object _lock = new();
    private readonly Stack<byte[]> _buffers = new();
    private readonly int _maxRetainedBuffers;
    private readonly Action<byte[]> _returnDelegate;

    private int _bufferLength;
    private bool _disposed;

    public FrameBufferPool(int maxRetainedBuffers = 12)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRetainedBuffers, 1);
        _maxRetainedBuffers = maxRetainedBuffers;
        _returnDelegate = Return;
    }

    public Action<byte[]> ReturnAction => _returnDelegate;

    public byte[] Rent(int exactByteLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(exactByteLength, 0);

        lock (_lock)
        {
            if (_disposed)
            {
                return new byte[exactByteLength];
            }

            if (_bufferLength != exactByteLength)
            {
                _buffers.Clear();
                _bufferLength = exactByteLength;
            }

            if (_buffers.Count > 0)
            {
                return _buffers.Pop();
            }
        }

        return new byte[exactByteLength];
    }

    public void Return(byte[] buffer)
    {
        if (buffer is null)
        {
            return;
        }

        lock (_lock)
        {
            if (_disposed || buffer.Length != _bufferLength || _buffers.Count >= _maxRetainedBuffers)
            {
                return;
            }

            _buffers.Push(buffer);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _buffers.Clear();
        }
    }
}
