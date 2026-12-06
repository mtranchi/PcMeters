using System.Globalization;

namespace PcMeters.Core.Meters;

public static class Format
{
    private const double bytesPerGigabyte = 1024d * 1024 * 1024;

    public static string Percent(double value_) =>
        Math.Round(value_).ToString("0", CultureInfo.InvariantCulture) + "%";

    public static string Gigabytes(double bytes_) =>
        (bytes_ / bytesPerGigabyte).ToString("0.0", CultureInfo.InvariantCulture);

    public static string Speed(double megabitsPerSecond_)
    {
        if (megabitsPerSecond_ >= 1000)
            return (megabitsPerSecond_ / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " Gbps";

        if (megabitsPerSecond_ >= 1)
            return megabitsPerSecond_.ToString("0.0", CultureInfo.InvariantCulture) + " Mbps";

        return (megabitsPerSecond_ * 1000).ToString("0", CultureInfo.InvariantCulture) + " Kbps";
    }
}
