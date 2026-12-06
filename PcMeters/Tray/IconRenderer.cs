using PcMeters.Core.Meters;

namespace PcMeters.Tray;

/// <summary>
/// Draws the one tray icon: a vertical bar per meter between a top and a bottom line. While anything
/// is in warning, the whole background turns red, the bar at fault is yellow and the rest are pale,
/// because a single thin red bar is too easy to miss.
/// </summary>
internal static class IconRenderer
{
    private static readonly Color trackColor = Color.FromArgb(70, 128, 128, 128);
    private static readonly Color borderColor = Color.FromArgb(170, 170, 170);
    private static readonly Color bystanderColor = Color.FromArgb(120, 255, 255, 255);

    public static readonly Color AlertColor = Color.FromArgb(255, 59, 48);
    public static readonly Color CulpritColor = Color.FromArgb(255, 235, 0);

    public static Color ColorFor(MeterKind kind_) => kind_ switch
    {
        MeterKind.Cpu => Color.FromArgb(27, 161, 226),
        MeterKind.Memory => Color.FromArgb(176, 112, 224),
        MeterKind.Disk => Color.FromArgb(108, 194, 74),
        MeterKind.NetworkIn => Color.FromArgb(242, 177, 52),
        MeterKind.NetworkOut => Color.FromArgb(230, 216, 74),
        _ => Color.FromArgb(46, 196, 182)
    };

    /// <summary>Equal for two readings that would draw the same picture, so an unchanged icon is not redrawn.</summary>
    public static string Key(IReadOnlyList<MeterReading> meters_, IReadOnlySet<string> alerts_, int size_) =>
        $"{size_}|" + string.Join("|", meters_.Select(m => $"{m.Id}:{barHeight(m, size_)}:{alerts_.Contains(m.Id)}"));

    public static Bitmap Draw(IReadOnlyList<MeterReading> meters_, IReadOnlySet<string> alerts_, int size_)
    {
        var bitmap = new Bitmap(size_, size_);
        using var graphics = Graphics.FromImage(bitmap);
        using var track = new SolidBrush(trackColor);
        var border = borderHeight(size_);
        var alerting = meters_.Any(m => alerts_.Contains(m.Id));

        if (alerting)
        {
            using var background = new SolidBrush(AlertColor);
            graphics.FillRectangle(background, 0, 0, size_, size_);
        }

        // Everything hidden (or no sample yet) leaves one blank block, still there to double-click.
        if (meters_.Count == 0)
            graphics.FillRectangle(track, 0, 0, size_, size_);

        var slots = BarLayout.Compute(meters_.Count, size_);
        var sameKindRun = 0;
        for (var i = 0; i < meters_.Count; i++)
        {
            var meter = meters_[i];
            sameKindRun = i > 0 && meters_[i - 1].Kind == meter.Kind ? sameKindRun + 1 : 0;
            // On small icons the bars touch, so every other disk or GPU is darker to keep them apart.
            var touching = i > 0 && slots[i].X == slots[i - 1].X + slots[i - 1].Width;
            if (!alerting)
                graphics.FillRectangle(track, slots[i].X, border, slots[i].Width, size_ - border * 2);

            var color = !alerting ? (touching && sameKindRun % 2 == 1 ? darker(ColorFor(meter.Kind)) : ColorFor(meter.Kind))
                : alerts_.Contains(meter.Id) ? CulpritColor
                : bystanderColor;
            var height = barHeight(meter, size_);
            using var fill = new SolidBrush(color);
            graphics.FillRectangle(fill, slots[i].X, size_ - border - height, slots[i].Width, height);
        }

        using var line = new SolidBrush(borderColor);
        graphics.FillRectangle(line, 0, 0, size_, border);
        graphics.FillRectangle(line, 0, size_ - border, size_, border);

        return bitmap;
    }

    // A bar never quite disappears, so you can always count which is which.
    private static int barHeight(MeterReading meter_, int size_)
    {
        var room = size_ - borderHeight(size_) * 2;
        var height = (int)Math.Round(Math.Clamp(meter_.Percent, 0, 100) * room / 100);
        return Math.Max(height, borderHeight(size_));
    }

    private static int borderHeight(int size_) => Math.Max(1, size_ / 20);

    private static Color darker(Color color_) => Color.FromArgb(color_.R * 3 / 5, color_.G * 3 / 5, color_.B * 3 / 5);
}
