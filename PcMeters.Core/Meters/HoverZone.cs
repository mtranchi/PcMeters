using System.Drawing;

namespace PcMeters.Core.Meters;

/// <summary>Where the pointer may be for the hover readout to stay open.</summary>
public static class HoverZone
{
    /// <summary>
    /// True on the readout itself, or in the strip between it and the icon that the pointer crosses to reach it
    /// (only as wide as the icon, so the neighbouring tray icons do not keep it open).
    /// </summary>
    public static bool KeepsPopupOpen(Rectangle icon_, Rectangle popup_, Point pointer_)
    {
        if (popup_.Contains(pointer_))
            return true;

        var apartVertically = popup_.Bottom <= icon_.Top || popup_.Top >= icon_.Bottom;
        var inBridge = apartVertically
            ? pointer_.X >= icon_.Left && pointer_.X < icon_.Right
            : pointer_.Y >= icon_.Top && pointer_.Y < icon_.Bottom;
        return inBridge && Rectangle.Union(icon_, popup_).Contains(pointer_);
    }
}
