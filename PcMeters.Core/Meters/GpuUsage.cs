using System.Text.RegularExpressions;

namespace PcMeters.Core.Meters;

/// <summary>
/// Task Manager's GPU percentage: add up every process's use of each engine, then take the busiest
/// engine on that adapter.
/// </summary>
public static partial class GpuUsage
{
    public static Dictionary<long, double> BusiestEngineByAdapter(IEnumerable<(string Instance, double Value)> samples_)
    {
        var engines = new Dictionary<(long Luid, string Engine), double>();

        foreach (var (instance, value) in samples_)
        {
            var match = engineName().Match(instance);
            if (!match.Success)
                continue;

            var high = Convert.ToUInt32(match.Groups["high"].Value, 16);
            var low = Convert.ToUInt32(match.Groups["low"].Value, 16);
            var key = (((long)high << 32) | low, match.Groups["engine"].Value);
            engines[key] = engines.GetValueOrDefault(key) + value;
        }

        return engines
            .GroupBy(e => e.Key.Luid)
            .ToDictionary(g => g.Key, g => Math.Min(100, g.Max(e => e.Value)));
    }

    [GeneratedRegex(@"luid_0x(?<high>[0-9A-Fa-f]+)_0x(?<low>[0-9A-Fa-f]+)_(?<engine>phys_\d+_eng_\d+)")]
    private static partial Regex engineName();
}
