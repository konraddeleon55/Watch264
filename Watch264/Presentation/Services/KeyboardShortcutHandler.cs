using System.Windows.Controls;
using System.Windows.Input;
using Watch264.Application.Abstractions;
using Watch264.Domain.Entities;

namespace Watch264.Presentation.Services;

internal sealed class KeyboardShortcutHandler
{
    private readonly IPlaybackTransport _transport;
    private readonly Func<int> _getTotalFrames;
    private readonly Func<PlaybackState> _getPlaybackState;
    private readonly KeyboardShortcutActions _actions;

    public KeyboardShortcutHandler(
        IPlaybackTransport transport,
        Func<int> getTotalFrames,
        Func<PlaybackState> getPlaybackState,
        KeyboardShortcutActions actions)
    {
        _transport = transport;
        _getTotalFrames = getTotalFrames;
        _getPlaybackState = getPlaybackState;
        _actions = actions;
    }

    public bool HandleKeyDown(KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox)
        {
            return false;
        }

        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        if (ctrl && e.Key == Key.O)
        {
            _actions.OpenFile();
            return true;
        }

        if (ctrl && e.Key == Key.E)
        {
            _actions.ExportMp4();
            return true;
        }

        switch (e.Key)
        {
            case Key.Space:
            case Key.K:
                _transport.TogglePlayPause();
                _actions.ShowOsd(_getPlaybackState() == PlaybackState.Playing ? "Playing" : "Paused");
                return true;

            case Key.Left:
                if (ctrl)
                {
                    _transport.JumpToPreviousKeyframe();
                    _actions.ShowOsd("Previous Keyframe");
                }
                else if (shift)
                {
                    _transport.JumpBySeconds(-5.0);
                    _actions.ShowOsd("-5s");
                }
                else
                {
                    _transport.StepBackward();
                }
                return true;

            case Key.OemComma:
                _transport.StepBackward();
                return true;

            case Key.Right:
                if (ctrl)
                {
                    _transport.JumpToNextKeyframe();
                    _actions.ShowOsd("Next Keyframe");
                }
                else if (shift)
                {
                    _transport.JumpBySeconds(5.0);
                    _actions.ShowOsd("+5s");
                }
                else
                {
                    _transport.StepForward();
                }
                return true;

            case Key.OemPeriod:
                _transport.StepForward();
                return true;

            case Key.Home:
                _transport.SeekToFrame(0);
                _actions.ShowOsd("Start");
                return true;

            case Key.End:
                _transport.SeekToFrame(Math.Max(0, _getTotalFrames() - 1));
                _actions.ShowOsd("End");
                return true;

            case Key.L:
                _actions.ToggleLoop();
                return true;

            case Key.F:
            case Key.F11:
                _actions.ToggleFullscreen();
                return true;

            case Key.Escape:
                return _actions.ExitFullscreen();

            case Key.I:
                _actions.ToggleInspector();
                return true;

            case Key.S:
                _actions.SaveSnapshot();
                return true;

            case Key.OemOpenBrackets:
                _actions.AdjustSpeedStep(-1);
                return true;

            case Key.OemCloseBrackets:
                _actions.AdjustSpeedStep(+1);
                return true;

            case Key.OemPlus:
            case Key.Add:
                _actions.ZoomIn();
                return true;

            case Key.OemMinus:
            case Key.Subtract:
                _actions.ZoomOut();
                return true;

            case Key.D0:
            case Key.NumPad0:
                _actions.ResetZoom();
                return true;

            default:
                return false;
        }
    }
}
