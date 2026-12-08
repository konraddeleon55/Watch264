namespace Watch264.Presentation.Services;

internal sealed record KeyboardShortcutActions(
    Action OpenFile,
    Action ExportMp4,
    Action SaveSnapshot,
    Action ToggleLoop,
    Action ToggleInspector,
    Action ToggleFullscreen,
    Func<bool> ExitFullscreen,
    Action<int> AdjustSpeedStep,
    Action ZoomIn,
    Action ZoomOut,
    Action ResetZoom,
    Action<string> ShowOsd);
