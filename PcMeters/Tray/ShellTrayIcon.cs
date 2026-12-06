using System.Runtime.InteropServices;

namespace PcMeters.Tray;

/// <summary>
/// A notification-area icon. WinForms' NotifyIcon hides the window and id needed to ask Windows
/// where the icon is, which the hover popup depends on, so this talks to the shell directly.
/// </summary>
internal sealed class ShellTrayIcon : NativeWindow, IDisposable
{
    private const int callbackMessage = 0x8000 + 1;
    private const int mouseMove = 0x0200;
    private const int leftDoubleClick = 0x0203;
    private const int contextMenu = 0x007B;
    private const uint add = 0, modify = 1, delete = 2, setVersion = 4;
    private const uint messageFlag = 1, iconFlag = 2, tipFlag = 4;
    private const uint id = 1;

    private readonly int taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private IntPtr icon;
    private bool added;

    public event Action MouseOver;
    public event Action DoubleClicked;
    public event Action MenuRequested;

    public ShellTrayIcon()
    {
        CreateHandle(new CreateParams());
    }

    /// <summary>
    /// The icon size, in pixels, for the screen the taskbar is on right now. Asked each time, so a
    /// scaling change or a different main screen gets a sharp icon without a restart.
    /// </summary>
    public int IconSize
    {
        get
        {
            const int smallIconWidth = 49;
            var dpi = GetDpiForWindow(FindWindowW("Shell_TrayWnd", null));
            var size = dpi == 0 ? 0 : GetSystemMetricsForDpi(smallIconWidth, dpi);
            return size > 0 ? size : SystemInformation.SmallIconSize.Width;
        }
    }

    /// <summary>False until Windows has accepted the icon (the taskbar may not be ready at sign-in).</summary>
    public bool IsAdded => added;

    /// <summary>Shows (or updates) the picture.</summary>
    public void Show(Bitmap picture_)
    {
        var previous = icon;
        icon = picture_.GetHicon();
        send();
        if (previous != IntPtr.Zero)
            DestroyIcon(previous);
    }

    public bool TryGetBounds(out Rectangle bounds_)
    {
        var identifier = new IconIdentifier { Size = (uint)Marshal.SizeOf<IconIdentifier>(), Window = Handle, Id = id };
        var found = Shell_NotifyIconGetRect(ref identifier, out var rectangle) == 0;
        bounds_ = Rectangle.FromLTRB(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom);
        return found;
    }

    /// <summary>Required before showing a menu, or it will not close when you click elsewhere.</summary>
    public void TakeFocus() => SetForegroundWindow(Handle);

    public void Dispose()
    {
        if (added)
        {
            var data = create();
            Shell_NotifyIconW(delete, ref data);
            added = false;
        }

        if (icon != IntPtr.Zero)
            DestroyIcon(icon);
        icon = IntPtr.Zero;
        DestroyHandle();
    }

    protected override void WndProc(ref Message message_)
    {
        if (message_.Msg == callbackMessage)
        {
            switch ((int)(message_.LParam.ToInt64() & 0xFFFF))
            {
                case mouseMove: MouseOver?.Invoke(); break;
                case leftDoubleClick: DoubleClicked?.Invoke(); break;
                case contextMenu: MenuRequested?.Invoke(); break;
            }
        }
        else if (message_.Msg == taskbarCreated && icon != IntPtr.Zero)
        {
            // Explorer restarted and forgot every icon.
            added = false;
            send();
        }

        base.WndProc(ref message_);
    }

    private IconData create() => new()
    {
        Size = (uint)Marshal.SizeOf<IconData>(),
        Window = Handle,
        Id = id,
        Tip = "PC Meters",
        Info = string.Empty,
        InfoTitle = string.Empty
    };

    private void send()
    {
        var data = create();
        // No "show tip" flag: with version 4 that suppresses the standard tooltip in favour of the popup.
        data.Flags = messageFlag | iconFlag | tipFlag;
        data.CallbackMessage = callbackMessage;
        data.Icon = icon;

        if (added && Shell_NotifyIconW(modify, ref data))
            return;

        // First show, or the taskbar was not ready earlier (common right after sign-in): try to add.
        added = Shell_NotifyIconW(add, ref data);
        if (added)
        {
            data.Version = 4;
            Shell_NotifyIconW(setVersion, ref data);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public int CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconIdentifier
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public Guid Item;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint message_, ref IconData data_);

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(ref IconIdentifier identifier_, out NativeRectangle rectangle_);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessageW(string name_);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon_);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window_);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string className_, string title_);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window_);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index_, uint dpi_);
}
