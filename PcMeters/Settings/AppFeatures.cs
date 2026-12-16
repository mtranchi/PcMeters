namespace PcMeters.Settings;

/// <summary>The user-visible feature list; keep it in step with what the app does.</summary>
internal static class AppFeatures
{
    public static readonly string[] All =
    {
        "One tray icon with a bar per meter, in Task Manager's order",
        "The download offers to install itself (Start menu, Windows' installed apps, no administrator rights), and a newer download updates it",
        "Once installed, the icon is put beside the clock rather than behind the ^ arrow (only if you have not chosen)",
        "Hover for live numbers and the top CPU and memory programs; the readout stays open while the pointer is on it",
        "Double-click for this window with live bars; it reopens where you left it",
        "The icon turns red, culprit in yellow, when CPU, memory or a GPU stays too high, even if its bar is hidden",
        "Show or hide any bar",
        "Starts with Windows after a delay (optional)",
        "Update check against GitHub releases, off until you tick it; \"Check now\" works either way and nothing is downloaded or installed for you",
        "Right-click for this window, Task Manager or Exit"
    };
}
