namespace Watch264.Application.Abstractions;

public interface IPlaybackTransport
{
    void Play();
    void Pause();
    void TogglePlayPause();
    void Stop();
    void SeekToFrame(int frameIndex);
    void StepForward();
    void StepBackward();
    void JumpToNextKeyframe();
    void JumpToPreviousKeyframe();
    void JumpBySeconds(double deltaSeconds);
}
