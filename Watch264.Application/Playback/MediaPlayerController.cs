using System.Diagnostics;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;

namespace Watch264.Application.Playback;

/// <summary>
/// Coordinates H.264 bitstream indexing, background prefetch decoding, bounded frame buffering,
/// coalesced seeking, frame-accurate stepping, and wall-clock paced playback.
/// </summary>
public sealed class MediaPlayerController : IPlaybackController
{
    private readonly IH264StreamIndexer _streamIndexer;
    private readonly IH264DecoderSessionFactory _decoderSessionFactory;
    private readonly PlaybackStateStore _stateStore = new();
    private readonly FrameLookaheadBuffer _lookahead = new();
    private readonly AutoResetEvent _decoderWake = new(false);
    private readonly AutoResetEvent _presenterWake = new(false);

    private CancellationTokenSource? _workerCts;
    private Task? _decoderTask;
    private Task? _presenterTask;
    private bool _disposed;

    public MediaPlayerController(
        IH264StreamIndexer streamIndexer,
        IH264DecoderSessionFactory decoderSessionFactory)
    {
        _streamIndexer = streamIndexer ?? throw new ArgumentNullException(nameof(streamIndexer));
        _decoderSessionFactory = decoderSessionFactory ?? throw new ArgumentNullException(nameof(decoderSessionFactory));
    }

    public event Action<DecodedVideoFrame>? FrameReady;
    public event Action<PlaybackState>? StateChanged;
    public event Action<H264StreamInfo>? StreamLoaded;

    public PlaybackState State => _stateStore.State;
    public H264StreamInfo? StreamInfo => _stateStore.StreamInfo;
    public int CurrentFrameIndex => _stateStore.CurrentFrameIndex;
    public int TotalFrames => _stateStore.TotalFrames;
    public double? FpsOverride => _stateStore.FpsOverride;
    public double EffectiveFps => _stateStore.EffectiveFps;
    public double PlaybackSpeed => _stateStore.PlaybackSpeed;
    public bool IsLooping => _stateStore.IsLooping;

    public async Task<H264StreamInfo> LoadAsync(
        string filePath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await StopWorkersAsync().ConfigureAwait(false);
        _lookahead.Flush();

        (IH264DecoderSession? oldDecoder, PlaybackState? loadingState) = _stateStore.BeginLoading();
        oldDecoder?.Dispose();
        NotifyStateChanged(loadingState);

        H264StreamInfo streamInfo = await Task.Run(
            () => _streamIndexer.IndexFile(filePath, progress, cancellationToken),
            cancellationToken).ConfigureAwait(false);

        if (streamInfo.AccessUnits.Count == 0)
        {
            NotifyStateChanged(_stateStore.SetEmpty());
            throw new InvalidDataException("No H.264 video frames (NAL slices) were found in this file.");
        }

        IH264DecoderSession? newDecoder = null;
        DecodedVideoFrame? firstFrame = null;

        try
        {
            await Task.Run(() =>
            {
                newDecoder = _decoderSessionFactory.Create(streamInfo);
                firstFrame = newDecoder.SeekToFrame(0);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            firstFrame?.ReleaseBuffer();
            newDecoder?.Dispose();
            NotifyStateChanged(_stateStore.SetEmpty());
            throw;
        }

        PlaybackState? playingState = _stateStore.CompleteLoading(
            streamInfo,
            newDecoder!,
            firstFrame?.FrameIndex ?? 0);
        NotifyStateChanged(playingState);

        StreamLoaded?.Invoke(streamInfo);
        if (firstFrame is not null)
        {
            FrameReady?.Invoke(firstFrame);
        }

        StartWorkers();
        return streamInfo;
    }

    public void Play()
    {
        (bool wake, PlaybackState? state) = _stateStore.Play();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void Pause()
    {
        (bool wake, PlaybackState? state) = _stateStore.Pause();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void TogglePlayPause()
    {
        (bool wake, PlaybackState? state) = _stateStore.TogglePlayPause();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void Stop()
    {
        (bool wake, PlaybackState? state) = _stateStore.Stop();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void SeekToFrame(int frameIndex)
    {
        if (_stateStore.SeekToFrame(frameIndex))
        {
            WakeAll();
        }
    }

    public void StepForward()
    {
        (bool wake, PlaybackState? state) = _stateStore.StepForward();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void StepBackward()
    {
        (bool wake, PlaybackState? state) = _stateStore.StepBackward();
        NotifyStateChanged(state);
        if (wake)
        {
            WakeAll();
        }
    }

    public void JumpToNextKeyframe()
    {
        if (_stateStore.JumpToNextKeyframe())
        {
            WakeAll();
        }
    }

    public void JumpToPreviousKeyframe()
    {
        if (_stateStore.JumpToPreviousKeyframe())
        {
            WakeAll();
        }
    }

    public void JumpBySeconds(double deltaSeconds)
    {
        if (_stateStore.JumpBySeconds(deltaSeconds))
        {
            WakeAll();
        }
    }

    public void SetFpsOverride(double? fps)
    {
        _stateStore.SetFpsOverride(fps);
        WakeAll();
    }

    public void SetPlaybackSpeed(double speed)
    {
        _stateStore.SetPlaybackSpeed(speed);
        WakeAll();
    }

    public void SetLoop(bool loop)
    {
        _stateStore.SetLoop(loop);
        if (loop)
        {
            _lookahead.ClearEndOfStream();
            WakeAll();
        }
    }

    private void WakeAll()
    {
        _decoderWake.Set();
        _presenterWake.Set();
    }

    private void NotifyStateChanged(PlaybackState? state)
    {
        if (state.HasValue)
        {
            StateChanged?.Invoke(state.Value);
        }
    }

    private void StartWorkers()
    {
        _workerCts = new CancellationTokenSource();
        CancellationToken ct = _workerCts.Token;

        _decoderTask = Task.Factory.StartNew(
            () => DecoderPrefetchLoop(ct),
            ct,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        _presenterTask = Task.Factory.StartNew(
            () => PresenterPacingLoop(ct),
            ct,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }

    private async Task StopWorkersAsync()
    {
        CancellationTokenSource? cts = _workerCts;
        Task? decoderTask = _decoderTask;
        Task? presenterTask = _presenterTask;
        _workerCts = null;
        _decoderTask = null;
        _presenterTask = null;

        if (cts is not null)
        {
            cts.Cancel();
            WakeAll();

            await AwaitWorkerQuietlyAsync(decoderTask).ConfigureAwait(false);
            await AwaitWorkerQuietlyAsync(presenterTask).ConfigureAwait(false);

            cts.Dispose();
        }
    }

    private static async Task AwaitWorkerQuietlyAsync(Task? worker)
    {
        if (worker is null)
        {
            return;
        }

        try
        {
            await worker.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown or reload.
        }
    }

    private void DecoderPrefetchLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                DecoderWorkSnapshot work = _stateStore.TakeDecoderWork();
                if (work.Decoder is null || work.StreamInfo is null)
                {
                    _decoderWake.WaitOne(50);
                    continue;
                }

                if (work.SeekTarget.HasValue)
                {
                    _lookahead.Flush();
                    DecodedVideoFrame? frame = work.Decoder.SeekToFrame(work.SeekTarget.Value);
                    if (frame is not null)
                    {
                        _stateStore.SetCurrentFrameIndex(frame.FrameIndex);
                        FrameReady?.Invoke(frame);
                    }

                    _presenterWake.Set();
                    continue;
                }

                if (work.StepDelta > 0)
                {
                    DecodedVideoFrame? frame = _lookahead.TryDequeue(out DecodedVideoFrame? prefetched, out _)
                        ? prefetched
                        : work.Decoder.DecodeNextFrame();

                    if (frame is not null)
                    {
                        _stateStore.SetCurrentFrameIndex(frame.FrameIndex);
                        FrameReady?.Invoke(frame);
                    }

                    continue;
                }

                if (!work.IsPlaying || !_lookahead.NeedsPrefetch)
                {
                    _decoderWake.WaitOne(50);
                    continue;
                }

                long generation = _lookahead.Generation;
                DecodedVideoFrame? nextFrame = work.Decoder.DecodeNextFrame();
                if (nextFrame is null)
                {
                    if (work.Loop && work.StreamInfo.AccessUnits.Count > 0)
                    {
                        DecodedVideoFrame? loopedFrame = work.Decoder.SeekToFrame(0);
                        if (loopedFrame is not null)
                        {
                            _lookahead.TryEnqueue(loopedFrame, generation);
                            _presenterWake.Set();
                            continue;
                        }
                    }

                    _lookahead.MarkEndOfStream(generation);
                    _presenterWake.Set();
                    _decoderWake.WaitOne(50);
                    continue;
                }

                _lookahead.TryEnqueue(nextFrame, generation);
                _presenterWake.Set();
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                // Recover from transient frame/seek errors without killing decoder worker.
                _decoderWake.WaitOne(20);
            }
        }
    }

    private void PresenterPacingLoop(CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        double nextFrameDeadlineMs = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                PresenterWorkSnapshot work = _stateStore.TakePresenterWork();
                if (!work.HasDecoder || !work.IsPlaying || work.HasPendingSeek)
                {
                    _presenterWake.WaitOne(50);
                    nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
                    continue;
                }

                if (work.ResetClock)
                {
                    nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
                }

                if (!_lookahead.HasFrameOrEndOfStream(out bool hasFrame, out bool isEndOfStream))
                {
                    _decoderWake.Set();
                    _presenterWake.WaitOne(15);
                    continue;
                }

                if (!hasFrame && isEndOfStream)
                {
                    NotifyStateChanged(_stateStore.PauseAtEndOfStream());
                    _lookahead.ClearEndOfStream();
                    continue;
                }

                double frameIntervalMs = 1000.0 / Math.Max(0.1, work.Fps * work.Speed);
                double targetDeadlineMs = nextFrameDeadlineMs + frameIntervalMs;
                double waitMs = targetDeadlineMs - clock.Elapsed.TotalMilliseconds;

                if (waitMs > 1.0)
                {
                    int sleepMs = (int)Math.Floor(waitMs);
                    if (sleepMs > 0)
                    {
                        _presenterWake.WaitOne(sleepMs);
                    }

                    // Re-check state after waking in case playback was paused, seeked, or re-timed.
                    if (ct.IsCancellationRequested)
                    {
                        break;
                    }

                    PresenterWorkSnapshot afterWait = _stateStore.TakePresenterWork();
                    if (!afterWait.IsPlaying || afterWait.HasPendingSeek)
                    {
                        nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
                        continue;
                    }

                    if (afterWait.ResetClock)
                    {
                        nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
                        continue;
                    }

                    if (clock.Elapsed.TotalMilliseconds + 1.0 < targetDeadlineMs)
                    {
                        continue;
                    }
                }

                if (!_lookahead.TryDequeue(out DecodedVideoFrame? readyFrame, out bool eofNow))
                {
                    if (eofNow)
                    {
                        NotifyStateChanged(_stateStore.PauseAtEndOfStream());
                        _lookahead.ClearEndOfStream();
                    }

                    continue;
                }

                _decoderWake.Set();

                if (waitMs < -frameIntervalMs * 4.0)
                {
                    // Avoid unbounded catch-up bursts when decoding slower than real time.
                    nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
                }
                else
                {
                    nextFrameDeadlineMs = targetDeadlineMs;
                }

                if (_stateStore.TryCommitPlayingFrame(readyFrame!.FrameIndex))
                {
                    FrameReady?.Invoke(readyFrame);
                }
                else
                {
                    readyFrame.ReleaseBuffer();
                }
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                _presenterWake.WaitOne(20);
                nextFrameDeadlineMs = clock.Elapsed.TotalMilliseconds;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopWorkersAsync().GetAwaiter().GetResult();
        _lookahead.Flush();

        IH264DecoderSession? decoder = _stateStore.ClearAndDetachDecoder();
        decoder?.Dispose();

        _decoderWake.Dispose();
        _presenterWake.Dispose();
    }
}
