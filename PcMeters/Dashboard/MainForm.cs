using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Settings;
using PcMeters.Updates;

namespace PcMeters.Dashboard;

/// <summary>
/// The one page: live meters (the tick boxes choose what the tray icon shows) and the settings.
/// Changes take effect as you make them. Deliberately not AutoSize: a self-resizing window cannot be
/// dragged between monitors with different scaling.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly AppSettings settings;
    private readonly UpdateService updates;
    private readonly Dictionary<string, (MeterBar Bar, Label Value)> rows = new();
    private readonly Panel scroller = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly TableLayoutPanel page = column();
    private readonly TableLayoutPanel meterTable = new()
    {
        ColumnCount = 3,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
    };

    private string meterIds;

    /// <summary>Raised after any setting changes.</summary>
    public event Action SettingsChanged;

    public MainForm(AppSettings settings_, UpdateService updates_)
    {
        settings = settings_;
        updates = updates_;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "PC Meters";
        Font = new Font("Segoe UI", 9f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 660);
        MinimumSize = new Size(440, 240);

        page.Padding = new Padding(12);
        // The column follows the window width; without this it keeps the widths from another monitor's scaling.
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        meterTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        meterTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        meterTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        heading("Live meters (ticked ones show in the tray icon; any that warns shows too)");
        page.Controls.Add(meterTable);

        heading("Turn red at");
        number("CPU %", settings.CpuWarnPercent, 1, 100, v => settings.CpuWarnPercent = v);
        number("Memory %", settings.MemoryWarnPercent, 1, 100, v => settings.MemoryWarnPercent = v);
        number("Seconds CPU or memory must stay there", settings.WarnAfterSeconds, 0, 600, v => settings.WarnAfterSeconds = v);
        number("GPU %", settings.GpuWarnPercent, 1, 100, v => settings.GpuWarnPercent = v);
        number("Seconds a GPU must stay there", settings.GpuWarnAfterSeconds, 0, 600, v => settings.GpuWarnAfterSeconds = v);

        heading("A full network bar means");
        number("Download Mbps", settings.DownloadMbps, 1, 100_000, v => settings.DownloadMbps = v);
        number("Upload Mbps", settings.UploadMbps, 1, 100_000, v => settings.UploadMbps = v);

        heading("Startup");
        page.Controls.Add(checkBox("Start with Windows", settings.StartWithWindows, v => settings.StartWithWindows = v));
        number("Seconds to wait after sign-in", settings.StartDelaySeconds, 0, 3600, v => settings.StartDelaySeconds = v);

        addUpdates();
        addFeatures();

        scroller.Controls.Add(page);
        Controls.Add(scroller);
        ResumeLayout(false);
        PerformLayout();
    }

    /// <summary>Refreshes the bars; rebuilds the rows when a device appears or goes away.</summary>
    public void ShowReadings(IReadOnlyList<MeterReading> meters_, IReadOnlySet<string> alerts_)
    {
        var ids = string.Join("|", meters_.Select(m => m.Id));
        if (ids != meterIds)
        {
            buildRows(meters_);
            meterIds = ids;
        }

        foreach (var meter in meters_)
        {
            var (bar, value) = rows[meter.Id];
            bar.Show(meter, alerts_.Contains(meter.Id));
            value.Text = meter.Value;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        restorePlace();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Moving focus commits a number that is still being typed.
        ActiveControl = null;
        rememberPlace();
        base.OnFormClosing(e);
    }

    // Nothing is contacted unless the box is ticked or the button is pressed.
    private void addUpdates()
    {
        heading("Updates");
        page.Controls.Add(checkBox("Check for updates once a day (contacts github.com, nothing else)",
            settings.CheckForUpdates, v => settings.CheckForUpdates = v));

        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        var check = new Button
        {
            Text = "Check now",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6, 1, 6, 1),
            AccessibleName = "Check for updates now"
        };
        var download = new Button
        {
            Text = "Open download page",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6, 1, 6, 1),
            Visible = false
        };
        var status = new Label
        {
            AutoSize = true,
            MaximumSize = scaled(300, 0),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(8, 6, 0, 0)
        };

        void show()
        {
            check.Enabled = updates.State != UpdateState.Checking;
            download.Visible = updates.State == UpdateState.Available;
            status.Text = updates.StatusText;
        }

        check.Click += async (_, _) => await updates.CheckAsync();
        download.Click += (_, _) => updates.OpenReleasePage();
        updates.Changed += show;
        FormClosed += (_, _) => updates.Changed -= show;
        show();

        row.Controls.Add(check);
        row.Controls.Add(download);
        row.Controls.Add(status);
        page.Controls.Add(row);
    }

    // Folded away until asked for, so the meters and settings get the room.
    private void addFeatures()
    {
        var button = new Button
        {
            Text = "Show features",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(6, 1, 6, 1),
            Margin = new Padding(0, 14, 0, 4)
        };
        var list = column();
        list.Dock = DockStyle.Fill;
        list.Visible = false;
        foreach (var feature in AppFeatures.All)
            list.Controls.Add(new Label { Text = "•  " + feature, AutoSize = true });

        button.Click += (_, _) =>
        {
            list.Visible = !list.Visible;
            button.Text = list.Visible ? "Hide features" : "Show features";
            if (list.Visible)
                scroller.ScrollControlIntoView(list);
        };
        page.Controls.Add(button);
        page.Controls.Add(list);
    }

    private void buildRows(IReadOnlyList<MeterReading> meters_)
    {
        meterTable.SuspendLayout();
        foreach (var old in meterTable.Controls.Cast<Control>().ToList())
            old.Dispose();
        meterTable.RowCount = 0;
        rows.Clear();

        foreach (var meter in meters_)
        {
            var id = meter.Id;
            var box = checkBox(meter.Label, !settings.HiddenMeters.Contains(id), shown_ =>
            {
                if (shown_)
                    settings.HiddenMeters.Remove(id);
                else
                    settings.HiddenMeters.Add(id);
            });
            var bar = new MeterBar { Size = scaled(120, 16), Anchor = AnchorStyles.Left | AnchorStyles.Right };
            var value = new Label
            {
                AutoSize = false,
                Size = scaled(140, 22),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Right
            };
            box.Anchor = AnchorStyles.Left;

            var row = meterTable.RowCount++;
            meterTable.Controls.Add(box, 0, row);
            meterTable.Controls.Add(bar, 1, row);
            meterTable.Controls.Add(value, 2, row);
            rows[id] = (bar, value);
        }

        meterTable.ResumeLayout(true);
    }

    private CheckBox checkBox(string text_, bool checked_, Action<bool> save_)
    {
        var box = new CheckBox { Text = text_, Checked = checked_, AutoSize = true };
        box.CheckedChanged += (_, _) =>
        {
            save_(box.Checked);
            SettingsChanged?.Invoke();
        };
        return box;
    }

    private static TableLayoutPanel column() => new()
    {
        ColumnCount = 1,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top
    };

    private void heading(string text_)
    {
        page.Controls.Add(new Label
        {
            Text = text_,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 10, 0, 4)
        });
    }

    private void number(string label_, int value_, int minimum_, int maximum_, Action<int> save_)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var input = new NumericUpDown
        {
            Minimum = minimum_,
            Maximum = maximum_,
            Value = Math.Clamp(value_, minimum_, maximum_),
            Width = 80,
            AccessibleName = label_
        };
        input.ValueChanged += (_, _) =>
        {
            save_((int)input.Value);
            SettingsChanged?.Invoke();
        };
        row.Controls.Add(input);
        row.Controls.Add(new Label { Text = label_, AutoSize = true, Anchor = AnchorStyles.Left });
        page.Controls.Add(row);
    }

    // Saved sizes are in 100%-scaling units so they carry between monitors.
    private void rememberPlace()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        settings.WindowLeft = bounds.Left;
        settings.WindowTop = bounds.Top;
        settings.WindowWidth = bounds.Width * 96 / DeviceDpi;
        settings.WindowHeight = bounds.Height * 96 / DeviceDpi;
        SettingsChanged?.Invoke();
    }

    private void restorePlace()
    {
        if (settings.WindowLeft is int left && settings.WindowTop is int top
            && settings.WindowWidth is int width && settings.WindowHeight is int height
            && Screen.AllScreens.Any(s => s.WorkingArea.Contains(left + 40, top + 10)))
        {
            // Move first: arriving on a monitor sets the scaling the size is then worked out with.
            Location = new Point(left, top);
            Size = scaled(width, height);
        }

        var area = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        Top = Math.Clamp(Top, area.Top, area.Bottom - Height);
    }

    private Size scaled(int width_, int height_) => new(width_ * DeviceDpi / 96, height_ * DeviceDpi / 96);
}
