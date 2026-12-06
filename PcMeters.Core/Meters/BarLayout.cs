namespace PcMeters.Core.Meters;

public record BarSlot(int X, int Width);

/// <summary>Where each bar sits inside a square tray icon.</summary>
public static class BarLayout
{
    public static IReadOnlyList<BarSlot> Compute(int count_, int iconWidth_)
    {
        var slots = new List<BarSlot>();
        if (count_ <= 0)
            return slots;

        var gap = iconWidth_ >= count_ * 3 ? 1 : 0;
        var width = Math.Max(1, (iconWidth_ - gap * (count_ - 1)) / count_);
        var left = Math.Max(0, (iconWidth_ - (width * count_ + gap * (count_ - 1))) / 2);

        for (var i = 0; i < count_; i++)
            slots.Add(new BarSlot(left + i * (width + gap), width));

        return slots;
    }

    /// <summary>The bar under (or nearest to) a horizontal position; -1 when there are no bars.</summary>
    public static int IndexAt(int count_, int iconWidth_, int x_)
    {
        var slots = Compute(count_, iconWidth_);
        var best = -1;
        var bestDistance = double.MaxValue;

        for (var i = 0; i < slots.Count; i++)
        {
            var distance = Math.Abs(x_ + 0.5 - (slots[i].X + slots[i].Width / 2.0));
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return best;
    }
}
