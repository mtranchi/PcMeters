using PcMeters.Core.Meters;
using PcMeters.Meters;
using PcMeters.Tray;

namespace PcMeters.Popup;

/// <summary>The live readout shown while the pointer is over the tray icon. Never takes focus.</summary>
internal sealed class MeterPopup : Form
{
    private const int rowHeight = 20;
    private const int padding = 10;
    private const int contentWidth = 270;

    private static readonly Color background = Color.FromArgb(32, 32, 32);
    private static readonly Color highlight = Color.FromArgb(64, 64, 64);
    private static readonly Color dim = Color.FromArgb(160, 160, 160);

    private IReadOnlyList<MeterReading> meters = Array.Empty<MeterReading>();
    private IReadOnlySet<string> alerts = new HashSet<string>();
    private string committed = string.Empty;
    private ProcessTop processes;
    private int highlighted = -1;

    public MeterPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = background;
        Font = new Font("Segoe UI", 9f);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int toolWindow = 0x00000080;
            const int noActivate = 0x08000000;
            var parameters = base.CreateParams;
            parameters.ExStyle |= toolWindow | noActivate;
            return parameters;
        }
    }

    public void SetData(IReadOnlyList<MeterReading> meters_, IReadOnlySet<string> alerts_, string committed_, ProcessTop processes_)
    {
        meters = meters_;
        alerts = alerts_;
        committed = committed_;
        processes = processes_;
        // Meter rows, then "Committed" and two titled lists of three.
        Size = new Size(scale(contentWidth), scale(padding * 2 + rowHeight * (meters.Count + 9) + 8));
        Invalidate();
    }

    public void Highlight(int index_)
    {
        if (index_ == highlighted)
            return;

        highlighted = index_;
        Invalidate();
    }

    /// <summary>Places the popup beside the icon, wherever the taskbar is.</summary>
    public void PlaceBy(Rectangle icon_)
    {
        var area = Screen.FromRectangle(icon_).WorkingArea;
        var x = Math.Clamp(icon_.Left + icon_.Width / 2 - Width / 2, area.Left, Math.Max(area.Left, area.Right - Width));
        var above = icon_.Top - Height - scale(6);
        var y = above >= area.Top ? above : icon_.Bottom + scale(6);
        Location = new Point(x, Math.Min(y, area.Bottom - Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        var y = scale(padding);

        for (var i = 0; i < meters.Count; i++)
        {
            var meter = meters[i];
            var alerting = alerts.Contains(meter.Id);

            if (i == highlighted)
            {
                using var brush = new SolidBrush(highlight);
                graphics.FillRectangle(brush, scale(4), y, Width - scale(8), scale(rowHeight));
            }

            using (var swatch = new SolidBrush(alerting ? IconRenderer.AlertColor : IconRenderer.ColorFor(meter.Kind)))
                graphics.FillRectangle(swatch, scale(padding), y + scale(5), scale(10), scale(10));

            drawPair(graphics, meter.Label, meter.Value, y, scale(padding + 16), alerting ? IconRenderer.AlertColor : Color.White);
            y += scale(rowHeight);
        }

        y += scale(8);
        drawPair(graphics, "Committed", committed, y, scale(padding), dim);
        y += scale(rowHeight);
        y = drawTop(graphics, "Top CPU", processes?.Cpu, p => p.Value.ToString("0.0") + "%", y);
        drawTop(graphics, "Top memory", processes?.Memory, p => Format.Gigabytes(p.Value) + " GB", y);

        using var border = new Pen(highlight);
        graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private void drawPair(Graphics graphics_, string left_, string right_, int y_, int x_, Color color_)
    {
        var area = new Rectangle(x_, y_, Width - x_ - scale(padding), scale(rowHeight));
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(graphics_, left_, Font, area, color_, flags | TextFormatFlags.Left);
        TextRenderer.DrawText(graphics_, right_, Font, area, color_, flags | TextFormatFlags.Right);
    }

    private int drawTop(Graphics graphics_, string title_, IReadOnlyList<ProcessUse> list_, Func<ProcessUse, string> value_, int y_)
    {
        drawPair(graphics_, title_, list_ == null ? "measuring..." : string.Empty, y_, scale(padding), dim);
        for (var i = 0; i < 3; i++)
        {
            y_ += scale(rowHeight);
            if (list_ != null && i < list_.Count)
                drawPair(graphics_, list_[i].Name, value_(list_[i]), y_, scale(padding + 16), Color.White);
        }

        return y_ + scale(rowHeight);
    }

    private int scale(int value_) => value_ * DeviceDpi / 96;
}
