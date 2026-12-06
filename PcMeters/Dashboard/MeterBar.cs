using PcMeters.Core.Meters;
using PcMeters.Tray;

namespace PcMeters.Dashboard;

/// <summary>One horizontal live bar, coloured like its bar in the tray icon.</summary>
internal sealed class MeterBar : Control
{
    private double percent;
    private bool alerting;
    private Color color;

    public MeterBar()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
    }

    public void Show(MeterReading meter_, bool alerting_)
    {
        percent = Math.Clamp(meter_.Percent, 0, 100);
        alerting = alerting_;
        color = IconRenderer.ColorFor(meter_.Kind);
        AccessibleName = $"{meter_.Label} {meter_.Value}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var track = new SolidBrush(alerting ? IconRenderer.AlertColor : Color.FromArgb(70, 128, 128, 128));
        e.Graphics.FillRectangle(track, ClientRectangle);

        using var fill = new SolidBrush(alerting ? IconRenderer.CulpritColor : color);
        e.Graphics.FillRectangle(fill, 0, 0, (int)Math.Round(Width * percent / 100), Height);
    }
}
