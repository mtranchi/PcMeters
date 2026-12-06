using System.Text.RegularExpressions;

namespace PcMeters.Core.Meters;

public static partial class NetworkName
{
    /// <summary>
    /// Windows also lists each driver layer stacked on an adapter ("Wi-Fi-QoS Packet Scheduler-0000")
    /// with the same traffic counts; those are not separate network connections.
    /// </summary>
    public static bool IsDriverLayer(string name_) => layerSuffix().IsMatch(name_);

    [GeneratedRegex(@"-\d{4}$")]
    private static partial Regex layerSuffix();
}
