using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;
using Watch264.Domain.Parsing;

namespace Watch264.Application.Playback;

internal sealed class PlaybackStateStore
{
    private readonly object _lock = new();

    private H264StreamInfo? _streamInfo;
    private IH264DecoderSession? _decoder;
    private PlaybackState _state = PlaybackState.Empty;

    private int _currentFrameIndex;
    private double? _fpsOverride;
    private double _playbackSpeed = 1.0;
    private bool _isLooping;

    private int? _pendingSeekFrame;
    private int _pendingStepDelta;
    private bool _resetClock;

    public PlaybackState State
    {
        get { lock (_lock) return _state; }
    }

    public H264StreamInfo? StreamInfo
    {
        get { lock (_lock) return _streamInfo; }
    }

    public int CurrentFrameIndex
    {
        get { lock (_lock) return _currentFrameIndex; }
    }

    public int TotalFrames
    {
        get { lock (_lock) return _streamInfo?.AccessUnits.Count ?? 0; }
    }

    public double? FpsOverride
    {
        get { lock (_lock) return _fpsOverride; }
    }

    public double EffectiveFps
    {
        get
        {
            lock (_lock)
            {
                return ResolveEffectiveFpsLocked();
            }
        }
    }

    public double PlaybackSpeed
    {
        get { lock (_lock) return _playbackSpeed; }
    }

    public bool IsLooping
    {
        get { lock (_lock) return _isLooping; }
    }

    public (IH264DecoderSession? OldDecoder, PlaybackState? TransitionedState) BeginLoading()
    {
        lock (_lock)
        {
            IH264DecoderSession? oldDecoder = _decoder;
            _decoder = null;
            _streamInfo = null;
            _currentFrameIndex = 0;
            _pendingSeekFrame = null;
            _pendingStepDelta = 0;
            PlaybackState? transitioned = TrySetStateLocked(PlaybackState.Loading);
            return (oldDecoder, transitioned);
        }
    }

    public PlaybackState? SetEmpty()
    {
        lock (_lock)
        {
            return TrySetStateLocked(PlaybackState.Empty);
        }
    }

    public PlaybackState? CompleteLoading(
        H264StreamInfo streamInfo,
        IH264DecoderSession decoder,
        int initialFrameIndex)
    {
        lock (_lock)
        {
            _streamInfo = streamInfo;
            _decoder = decoder;
            _currentFrameIndex = initialFrameIndex;
            _pendingSeekFrame = null;
            _pendingStepDelta = 0;
            _resetClock = true;
            return TrySetStateLocked(PlaybackState.Playing);
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) Play()
    {
        lock (_lock)
        {
            return PlayLocked();
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) Pause()
    {
        lock (_lock)
        {
            return PauseLocked();
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) TogglePlayPause()
    {
        lock (_lock)
        {
            if (_decoder is null || _streamInfo is null)
            {
                return (false, null);
            }

            if (_state == PlaybackState.Playing)
            {
                return PauseLocked();
            }

            if (_state == PlaybackState.Paused)
            {
                return PlayLocked();
            }

            return (false, null);
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) Stop()
    {
        lock (_lock)
        {
            if (_decoder is null)
            {
                return (false, null);
            }

            _pendingStepDelta = 0;
            _pendingSeekFrame = 0;
            return (true, TrySetStateLocked(PlaybackState.Paused));
        }
    }

    public bool SeekToFrame(int frameIndex)
    {
        lock (_lock)
        {
            if (_decoder is null || _streamInfo is null || _streamInfo.AccessUnits.Count == 0)
            {
                return false;
            }

            int clamped = Math.Clamp(frameIndex, 0, _streamInfo.AccessUnits.Count - 1);
            _pendingStepDelta = 0;
            _pendingSeekFrame = clamped;
            _resetClock = true;
            return true;
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) StepForward()
    {
        lock (_lock)
        {
            if (_decoder is null || _streamInfo is null)
            {
                return (false, null);
            }

            PlaybackState? transitioned = TrySetStateLocked(PlaybackState.Paused);
            if (_currentFrameIndex < _streamInfo.AccessUnits.Count - 1)
            {
                _pendingStepDelta = 1;
                return (true, transitioned);
            }

            return (false, transitioned);
        }
    }

    public (bool Wake, PlaybackState? TransitionedState) StepBackward()
    {
        lock (_lock)
        {
            if (_decoder is null || _streamInfo is null)
            {
                return (false, null);
            }

            PlaybackState? transitioned = TrySetStateLocked(PlaybackState.Paused);
            int target = Math.Max(0, (_pendingSeekFrame ?? _currentFrameIndex) - 1);
            _pendingStepDelta = 0;
            _pendingSeekFrame = target;
            return (true, transitioned);
        }
    }

    public bool JumpToNextKeyframe()
    {
        lock (_lock)
        {
            if (_streamInfo is null || _streamInfo.KeyframeIndices.Count == 0)
            {
                return false;
            }

            int current = _pendingSeekFrame ?? _currentFrameIndex;
            int? nextKf = KeyframeNavigator.FindNextKeyframe(_streamInfo.KeyframeIndices, current);
            if (!nextKf.HasValue)
            {
                return false;
            }

            _pendingStepDelta = 0;
            _pendingSeekFrame = nextKf.Value;
            _resetClock = true;
            return true;
        }
    }

    public bool JumpToPreviousKeyframe()
    {
        lock (_lock)
        {
            if (_streamInfo is null || _streamInfo.KeyframeIndices.Count == 0)
            {
                return false;
            }

            int current = _pendingSeekFrame ?? _currentFrameIndex;
            _pendingStepDelta = 0;
            _pendingSeekFrame = KeyframeNavigator.FindPreviousKeyframe(_streamInfo.KeyframeIndices, current);
            _resetClock = true;
            return true;
        }
    }

    public bool JumpBySeconds(double deltaSeconds)
    {
        lock (_lock)
        {
            if (_streamInfo is null || _streamInfo.AccessUnits.Count == 0)
            {
                return false;
            }

            int current = _pendingSeekFrame ?? _currentFrameIndex;
            double fps = ResolveEffectiveFpsLocked();
            _pendingStepDelta = 0;
            _pendingSeekFrame = KeyframeNavigator.CalculateTimeJumpTarget(
                current,
                deltaSeconds,
                fps,
                _streamInfo.AccessUnits.Count);
            _resetClock = true;
            return true;
        }
    }

    public void SetFpsOverride(double? fps)
    {
        lock (_lock)
        {
            _fpsOverride = fps is > 0 ? fps : null;
            _resetClock = true;
        }
    }

    public void SetPlaybackSpeed(double speed)
    {
        lock (_lock)
        {
            _playbackSpeed = Math.Clamp(speed, 0.1, 16.0);
            _resetClock = true;
        }
    }

    public void SetLoop(bool loop)
    {
        lock (_lock)
        {
            _isLooping = loop;
        }
    }

    public DecoderWorkSnapshot TakeDecoderWork()
    {
        lock (_lock)
        {
            var snapshot = new DecoderWorkSnapshot(
                SeekTarget: _pendingSeekFrame,
                StepDelta: _pendingStepDelta,
                IsPlaying: _state == PlaybackState.Playing,
                Loop: _isLooping,
                Decoder: _decoder,
                StreamInfo: _streamInfo);

            _pendingSeekFrame = null;
            _pendingStepDelta = 0;
            return snapshot;
        }
    }

    public PresenterWorkSnapshot TakePresenterWork()
    {
        lock (_lock)
        {
            var snapshot = new PresenterWorkSnapshot(
                IsPlaying: _state == PlaybackState.Playing,
                ResetClock: _resetClock,
                HasPendingSeek: _pendingSeekFrame.HasValue,
                Fps: ResolveEffectiveFpsLocked(),
                Speed: _playbackSpeed,
                HasDecoder: _decoder is not null && _streamInfo is not null);

            _resetClock = false;
            return snapshot;
        }
    }

    public PlaybackWorkSnapshot TakeWorkSnapshot()
    {
        lock (_lock)
        {
            var snapshot = new PlaybackWorkSnapshot(
                SeekTarget: _pendingSeekFrame,
                StepDelta: _pendingStepDelta,
                IsPlaying: _state == PlaybackState.Playing,
                ResetClock: _resetClock,
                Fps: ResolveEffectiveFpsLocked(),
                Speed: _playbackSpeed,
                Loop: _isLooping,
                Decoder: _decoder,
                StreamInfo: _streamInfo);

            _pendingSeekFrame = null;
            _pendingStepDelta = 0;
            _resetClock = false;
            return snapshot;
        }
    }

    public void SetCurrentFrameIndex(int frameIndex)
    {
        lock (_lock)
        {
            _currentFrameIndex = frameIndex;
        }
    }

    public bool TryCommitPlayingFrame(int frameIndex)
    {
        lock (_lock)
        {
            if (_pendingSeekFrame.HasValue || _state != PlaybackState.Playing)
            {
                return false;
            }

            _currentFrameIndex = frameIndex;
            return true;
        }
    }

    public PlaybackState? PauseAtEndOfStream()
    {
        lock (_lock)
        {
            return TrySetStateLocked(PlaybackState.Paused);
        }
    }

    public IH264DecoderSession? ClearAndDetachDecoder()
    {
        lock (_lock)
        {
            IH264DecoderSession? decoder = _decoder;
            _decoder = null;
            _streamInfo = null;
            return decoder;
        }
    }

    private (bool Wake, PlaybackState? TransitionedState) PlayLocked()
    {
        if (_decoder is null || _streamInfo is null)
        {
            return (false, null);
        }

        if (_currentFrameIndex >= _streamInfo.AccessUnits.Count - 1)
        {
            _pendingSeekFrame = 0;
        }

        _resetClock = true;
        return (true, TrySetStateLocked(PlaybackState.Playing));
    }

    private (bool Wake, PlaybackState? TransitionedState) PauseLocked()
    {
        if (_decoder is null || _state != PlaybackState.Playing)
        {
            return (false, null);
        }

        return (true, TrySetStateLocked(PlaybackState.Paused));
    }

    private double ResolveEffectiveFpsLocked()
    {
        if (_fpsOverride is > 0)
        {
            return _fpsOverride.Value;
        }

        return _streamInfo?.DetectedFps is > 0 ? _streamInfo.DetectedFps : 30.0;
    }

    private PlaybackState? TrySetStateLocked(PlaybackState newState)
    {
        if (_state == newState)
        {
            return null;
        }

        _state = newState;
        return newState;
    }
}
