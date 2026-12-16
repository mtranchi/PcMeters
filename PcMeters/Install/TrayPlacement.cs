using Microsoft.Win32;

namespace PcMeters.Install;

public enum Placement
{
    /// <summary>Windows has not recorded the icon yet (or is too old to have the setting): try later.</summary>
    NotListed,
    /// <summary>The user has already chosen where the icon goes.</summary>
    LeftAlone,
    Moved
}

/// <summary>
/// Puts the icon beside the clock instead of behind the ^ arrow, which is where Windows 11 starts every
/// new one. There is no supported call for this: it is the value behind Settings, Taskbar, "Other system
/// tray icons", so a future Windows may ignore it. Only ever set when the user has made no choice.
/// </summary>
internal static class TrayPlacement
{
    private const string listKey = @"Control Panel\NotifyIconSettings";
    private const string shownValue = "IsPromoted";

    public static Placement Promote(string exePath_)
    {
        using var list = Registry.CurrentUser.OpenSubKey(listKey);
        if (list == null)
            return Placement.NotListed;

        var result = Placement.NotListed;
        foreach (var name in list.GetSubKeyNames())
        {
            using var entry = list.OpenSubKey(name, writable: true);
            if (!string.Equals(entry?.GetValue("ExecutablePath") as string, exePath_, StringComparison.OrdinalIgnoreCase))
                continue;

            if (entry.GetValue(shownValue) != null)
                return Placement.LeftAlone;

            entry.SetValue(shownValue, 1, RegistryValueKind.DWord);
            result = Placement.Moved;
        }

        return result;
    }
}
