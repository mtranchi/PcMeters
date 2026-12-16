using PcMeters.Core.Settings;

namespace PcMeters.Core.Meters;

/// <summary>
/// Which meters are in warning: CPU, memory and each GPU. Hidden meters are watched too, and come
/// back on the icon for as long as they warn.
/// </summary>
public class Warnings
{
    public static IReadOnlyList<MeterReading> Shown(IReadOnlyList<MeterReading> meters_,
        IReadOnlySet<string> hidden_, IReadOnlySet<string> alerts_) =>
        meters_.Where(m => !hidden_.Contains(m.Id) || alerts_.Contains(m.Id)).ToList();

    /// <summary>Takes every reading, hidden or not, and returns the ids in warning.</summary>
    public IReadOnlySet<string> Update(IReadOnlyList<MeterReading> meters_, AppSettings settings_, DateTime now_)
    {
        var alerts = new HashSet<string>();
        foreach (var meter in meters_)
        {
            (int Percent, int Seconds)? limit = meter.Kind switch
            {
                MeterKind.Cpu => (settings_.CpuWarnPercent, settings_.WarnAfterSeconds),
                MeterKind.Memory => (settings_.MemoryWarnPercent, settings_.WarnAfterSeconds),
                MeterKind.Gpu => (settings_.GpuWarnPercent, settings_.GpuWarnAfterSeconds),
                _ => null
            };
            if (limit == null)
                continue;

            if (!trackers.TryGetValue(meter.Id, out var tracker))
                trackers[meter.Id] = tracker = new AlertTracker();
            if (tracker.Update(meter.Percent, limit.Value.Percent, TimeSpan.FromSeconds(limit.Value.Seconds), now_))
                alerts.Add(meter.Id);
        }

        // A device that goes away starts its count again when it returns.
        foreach (var gone in trackers.Keys.Except(meters_.Select(m => m.Id)).ToList())
            trackers.Remove(gone);

        return alerts;
    }

    private readonly Dictionary<string, AlertTracker> trackers = new();
}
