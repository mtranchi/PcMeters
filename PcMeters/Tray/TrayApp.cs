using System.Diagnostics;
using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Core.Updates;
using PcMeters.Dashboard;
using PcMeters.Install;
using PcMeters.Meters;
using PcMeters.Popup;
using PcMeters.Settings;
using PcMeters.Updates;

namespace PcMeters.Tray;

/// <summary>Owns the tray icon: samples once a second, draws it, and handles hover and clicks.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly AppSettings settings;
    private readonly SystemSampler sampler = new();
    private readonly ShellTrayIcon icon = new();
    private readonly MeterPopup popup = new();
    private readonly ContextMenuStrip menu = new();
    private readonly AlertTracker cpuAlert = new();
    private readonly AlertTracker memoryAlert = new();
    private readonly System.Windows.Forms.Timer sampleTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer hoverTimer = new() { Interval = 250 };
    private readonly System.Windows.Forms.Timer watchTimer = new() { Interval = 100 };
    private readonly UpdateService updates = new();
    private readonly ToolStripMenuItem updateItem = new() { Visible = false };
    // First check shortly after start (so it never competes with sign-in), then once a day.
    private readonly System.Windows.Forms.Timer updateTimer = new() { Interval = 2 * 60 * 1000 };

    private Snapshot snapshot;
    private HashSet<string> alerts = new();
    private ProcessSampler processSampler;
    private ProcessTop processes;
    private readonly System.Windows.Forms.Timer startupTimer = new() { Interval = 1500 };

    // Windows records a new icon a moment after it first appears, so look a few times.
    private readonly System.Windows.Forms.Timer placeTimer = new() { Interval = 2000 };
    private int placeTries;

    private MainForm window;
    private (bool, int) appliedStartup;
    private string drawnKey;
    private bool sampling;

    /// <summary>Set on exit when the program should be started again from its installed place.</summary>
    public string RestartAs { get; private set; }

    public TrayApp()
    {
        settings = AppSettings.Load(Program.SettingsPath);

        updateItem.Click += (_, _) => updates.OpenReleasePage();
        menu.Items.Add(updateItem);
        menu.Items.Add("Open PC Meters", null, (_, _) => showWindow());
        menu.Items.Add("Open Task Manager", null, (_, _) => openTaskManager());
        if (Installer.CanInstall)
            menu.Items.Add("Install on this PC", null, (_, _) => install());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        icon.MouseOver += () =>
        {
            if (!popup.Visible && !menu.Visible)
                hoverTimer.Start();
        };
        icon.DoubleClicked += showWindow;
        icon.MenuRequested += () =>
        {
            hidePopup();
            icon.TakeFocus();
            menu.Show(Cursor.Position);
        };

        sampleTimer.Tick += async (_, _) => await refresh();
        hoverTimer.Tick += (_, _) => showPopup();
        watchTimer.Tick += (_, _) => followPointer();
        startupTimer.Tick += (_, _) => applyStartup();
        updates.Changed += showUpdateInMenu;
        placeTimer.Tick += (_, _) => placeIcon();
        if (!settings.TrayIconPlaced
            && string.Equals(Environment.ProcessPath, Installer.InstalledExe, StringComparison.OrdinalIgnoreCase))
            placeTimer.Start();
        updateTimer.Tick += async (_, _) => await checkForUpdates();

        draw(Array.Empty<MeterReading>());
        sampleTimer.Start();
        applyStartup();
        // Runs even with the box unticked so ticking it later needs no restart; the tick decides.
        updateTimer.Start();
    }

    protected override void ExitThreadCore()
    {
        sampleTimer.Stop();
        updateTimer.Stop();
        window?.Close();
        if (startupTimer.Enabled)
            applyStartup();
        hidePopup();
        icon.Dispose();
        popup.Dispose();
        menu.Dispose();
        // A sample may still be running on a worker thread; process exit cleans that up.
        if (!sampling)
            sampler.Dispose();
        base.ExitThreadCore();
    }

    private void applyStartup()
    {
        try
        {
            startupTimer.Stop();
            appliedStartup = (settings.StartWithWindows, settings.StartDelaySeconds);
            StartupTask.Apply(settings.StartWithWindows, settings.StartDelaySeconds);
        }
        catch (Exception exception)
        {
            Program.Log(exception);
        }
    }

    private async Task checkForUpdates()
    {
        updateTimer.Interval = (int)UpdateCheck.Interval.TotalMilliseconds;
        if (settings.CheckForUpdates)
            await updates.CheckAsync();
    }

    private void draw(IReadOnlyList<MeterReading> meters_)
    {
        var size = icon.IconSize;
        var key = IconRenderer.Key(meters_, alerts, size);
        if (key == drawnKey && icon.IsAdded)
            return;

        using var picture = IconRenderer.Draw(meters_, alerts, size);
        icon.Show(picture);
        drawnKey = key;
    }

    private void followPointer()
    {
        if (!icon.TryGetBounds(out var bounds))
        {
            hidePopup();
            return;
        }

        if (!bounds.Contains(Cursor.Position))
        {
            // Moving onto the readout (to read or select it) keeps it open; leaving both closes it.
            if (HoverZone.KeepsPopupOpen(bounds, popup.Bounds, Cursor.Position))
                popup.Highlight(-1);
            else
                hidePopup();
            return;
        }

        // The picture is centred inside the (wider) clickable slot.
        var size = icon.IconSize;
        var x = Cursor.Position.X - bounds.Left - (bounds.Width - size) / 2;
        popup.Highlight(BarLayout.IndexAt(visible().Count, size, x));
    }

    private void hidePopup()
    {
        hoverTimer.Stop();
        watchTimer.Stop();
        popup.Hide();
        // A running sample may still hold this; it is only disposed once the sample is done.
        if (!sampling)
            processSampler?.Dispose();
        processSampler = null;
        processes = null;
    }

    private void install()
    {
        if (!Installer.TryInstall())
            return;

        RestartAs = Installer.InstalledExe;
        ExitThread();
    }

    private static void openTaskManager()
    {
        try
        {
            Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            Program.Log(exception);
        }
    }

    private async Task refresh()
    {
        if (sampling)
            return;

        sampling = true;
        var processSource = processSampler;
        try
        {
            var (next, top) = await Task.Run(() => (sampler.Sample(settings), processSource?.Sample()));
            snapshot = next;
            if (processSource == processSampler)
                processes = top;

            updateAlerts();
            draw(visible());
            if (window != null && window.WindowState != FormWindowState.Minimized)
                window.ShowReadings(snapshot.Meters, alerts);
            if (popup.Visible)
                updatePopup();
        }
        catch (Exception exception)
        {
            Program.Log(exception);
        }
        finally
        {
            sampling = false;
            // The popup closed while this sample ran, so nobody else disposed its process counters.
            if (processSource != processSampler)
                processSource?.Dispose();
        }
    }

    private void showPopup()
    {
        hoverTimer.Stop();
        if (snapshot == null || !icon.TryGetBounds(out var bounds) || !bounds.Contains(Cursor.Position))
            return;

        try
        {
            processSampler = new ProcessSampler();
        }
        catch (InvalidOperationException exception)
        {
            Program.Log(exception);
        }

        updatePopup();
        popup.PlaceBy(bounds);
        popup.Show();
        watchTimer.Start();
    }

    private void showWindow()
    {
        hidePopup();
        if (window == null)
        {
            window = new MainForm(settings, updates);
            window.SettingsChanged += settingsChanged;
            window.FormClosed += (_, _) => window = null;
            if (snapshot != null)
                window.ShowReadings(snapshot.Meters, alerts);
            window.Show();
        }

        if (window.WindowState == FormWindowState.Minimized)
            window.WindowState = FormWindowState.Normal;
        window.Activate();
    }

    private void settingsChanged()
    {
        try
        {
            settings.Save(Program.SettingsPath);
        }
        catch (IOException exception)
        {
            Program.Log(exception);
        }

        draw(visible());
        // Registering the logon task runs a program, so wait for the number to stop changing.
        if (appliedStartup != (settings.StartWithWindows, settings.StartDelaySeconds))
        {
            startupTimer.Stop();
            startupTimer.Start();
        }
    }

    // Once per user: beside the clock instead of behind the ^ arrow.
    private void placeIcon()
    {
        try
        {
            var placement = TrayPlacement.Promote(Installer.InstalledExe);
            if (placement == Placement.NotListed && ++placeTries < 15)
                return;

            placeTimer.Stop();
            if (placement == Placement.NotListed)
                return;

            settings.TrayIconPlaced = true;
            settings.Save(Program.SettingsPath);
        }
        catch (Exception exception)
        {
            placeTimer.Stop();
            Program.Log(exception);
        }
    }

    private void showUpdateInMenu()
    {
        updateItem.Visible = updates.State == UpdateState.Available;
        if (updateItem.Visible)
            updateItem.Text = $"Update available: version {updates.Latest.Version.ToString(3)} (open download page)";
    }

    private void updateAlerts()
    {
        var now = DateTime.UtcNow;
        var sustain = TimeSpan.FromSeconds(settings.WarnAfterSeconds);
        var next = new HashSet<string>();

        foreach (var meter in snapshot.Meters)
        {
            if (meter.Kind == MeterKind.Cpu && cpuAlert.Update(meter.Percent, settings.CpuWarnPercent, sustain, now))
                next.Add(meter.Id);
            if (meter.Kind == MeterKind.Memory && memoryAlert.Update(meter.Percent, settings.MemoryWarnPercent, sustain, now))
                next.Add(meter.Id);
        }

        alerts = next;
    }

    private void updatePopup()
    {
        var committed = $"{Format.Gigabytes(snapshot.Memory.CommittedBytes)} / {Format.Gigabytes(snapshot.Memory.CommitLimitBytes)} GB";
        popup.SetData(visible(), alerts, committed, processes);
    }

    private IReadOnlyList<MeterReading> visible() =>
        snapshot == null
            ? Array.Empty<MeterReading>()
            : snapshot.Meters.Where(m => !settings.HiddenMeters.Contains(m.Id)).ToList();
}
