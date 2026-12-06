using System.Net.NetworkInformation;
using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Native;

namespace PcMeters.Meters;

internal record Snapshot(IReadOnlyList<MeterReading> Meters, MemoryState Memory);

/// <summary>
/// Reads every meter, in Task Manager's order: CPU, memory, disks, network, GPUs. A PC that cannot
/// provide one (no GPU counters in a virtual machine, disk counters switched off) simply has no bar
/// for it.
/// </summary>
internal sealed class SystemSampler : IDisposable
{
    private static readonly TimeSpan deviceRefresh = TimeSpan.FromSeconds(10);

    private readonly PdhQuery query = new();
    private readonly IntPtr cpu;
    private readonly IntPtr diskIdle;
    private readonly IntPtr gpuEngines;
    private readonly Dictionary<string, (long Received, long Sent, long Ticks)> previousTraffic = new();

    private List<NetworkInterface> networks = new();
    private List<GpuAdapter> gpus = new();
    private DateTime devicesReadAt = DateTime.MinValue;

    public SystemSampler()
    {
        // "Utility" is what Task Manager shows; "Time" is the older counter every Windows has.
        cpu = query.TryAdd(
            @"\Processor Information(_Total)\% Processor Utility",
            @"\Processor(_Total)\% Processor Time");
        diskIdle = query.TryAdd(@"\PhysicalDisk(*)\% Idle Time");
        gpuEngines = query.TryAdd(@"\GPU Engine(*)\Utilization Percentage");
        query.Collect();
    }

    public Snapshot Sample(AppSettings settings_)
    {
        refreshDevices();
        query.Collect();

        var meters = new List<MeterReading>();
        var memory = SystemMemory.Read();

        if (cpu != IntPtr.Zero)
        {
            var percent = Math.Clamp(query.Value(cpu), 0, 100);
            meters.Add(new MeterReading("cpu", "CPU", MeterKind.Cpu, percent, Format.Percent(percent)));
        }

        meters.Add(new MeterReading("memory", "Memory", MeterKind.Memory, memory.UsedPercent,
            $"{Format.Percent(memory.UsedPercent)}   {Format.Gigabytes(memory.UsedBytes)} / {Format.Gigabytes(memory.TotalBytes)} GB"));

        addDisks(meters);
        addNetworks(meters, settings_);
        addGpus(meters);

        return new Snapshot(meters, memory);
    }

    public void Dispose() => query.Dispose();

    private void addDisks(List<MeterReading> meters_)
    {
        if (diskIdle == IntPtr.Zero)
            return;

        var disks = query.Values(diskIdle)
            .Select(v => (Disk: DiskName.Parse(v.Instance), Active: Math.Clamp(100 - v.Value, 0, 100)))
            .Where(d => d.Disk != null)
            .OrderBy(d => d.Disk.Index);

        foreach (var (disk, active) in disks)
            meters_.Add(new MeterReading($"disk:{disk.Index}", disk.Label, MeterKind.Disk, active, Format.Percent(active)));
    }

    private void addGpus(List<MeterReading> meters_)
    {
        if (gpuEngines == IntPtr.Zero)
            return;

        var usage = GpuUsage.BusiestEngineByAdapter(query.Values(gpuEngines));

        for (var i = 0; i < gpus.Count; i++)
        {
            var percent = usage.GetValueOrDefault(gpus[i].Luid);
            meters_.Add(new MeterReading($"gpu:{i}", $"GPU {i} ({gpus[i].Maker})", MeterKind.Gpu, percent, Format.Percent(percent)));
        }
    }

    private void addNetworks(List<MeterReading> meters_, AppSettings settings_)
    {
        foreach (var network in networks)
        {
            long received = 0, sent = 0;
            try
            {
                var statistics = network.GetIPStatistics();
                received = statistics.BytesReceived;
                sent = statistics.BytesSent;
            }
            catch (NetworkInformationException)
            {
                // The adapter went away between refreshes; show it as idle until the next one.
            }

            var now = Environment.TickCount64;
            double downMegabits = 0, upMegabits = 0;
            if (previousTraffic.TryGetValue(network.Id, out var previous) && now > previous.Ticks)
            {
                var seconds = (now - previous.Ticks) / 1000d;
                downMegabits = Math.Max(0, received - previous.Received) * 8 / seconds / 1_000_000;
                upMegabits = Math.Max(0, sent - previous.Sent) * 8 / seconds / 1_000_000;
            }

            previousTraffic[network.Id] = (received, sent, now);

            // Two of the same kind need Windows' own names to tell them apart.
            var kind = kindName(network);
            var name = networks.Count(n => kindName(n) == kind) > 1 ? network.Name : kind;
            meters_.Add(new MeterReading($"net:{network.Name}:in", $"{name} in", MeterKind.NetworkIn,
                Math.Min(100, downMegabits * 100 / settings_.DownloadMbps), Format.Speed(downMegabits)));
            meters_.Add(new MeterReading($"net:{network.Name}:out", $"{name} out", MeterKind.NetworkOut,
                Math.Min(100, upMegabits * 100 / settings_.UploadMbps), Format.Speed(upMegabits)));
        }
    }

    private static bool carriesTraffic(NetworkInterface network_) =>
        network_.OperationalStatus == OperationalStatus.Up
        && network_.NetworkInterfaceType != NetworkInterfaceType.Loopback
        && network_.GetIPProperties().GatewayAddresses.Count > 0;

    private static string kindName(NetworkInterface network_) => network_.NetworkInterfaceType switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
        NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => "Cellular",
        _ => "Ethernet"
    };

    private static List<NetworkInterface> findNetworks()
    {
        try
        {
            var all = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => !NetworkName.IsDriverLayer(n.Name))
                .ToList();
            var real = all.Where(isRealNetwork).ToList();

            // In a virtual machine, or behind a virtual switch, the only connection is a "virtual" one.
            if (!real.Any(carriesTraffic))
                real = real.Union(all.Where(carriesTraffic)).ToList();

            return real.OrderBy(n => n.Name).ToList();
        }
        catch (NetworkInformationException)
        {
            return new List<NetworkInterface>();
        }
    }

    // Wi-Fi is always listed (idle when disconnected); wired and cellular only when carrying the network.
    private static bool isRealNetwork(NetworkInterface network_)
    {
        if (network_.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
            return false;

        return network_.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Wireless80211 => true,
            NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
                or NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => carriesTraffic(network_),
            _ => false
        };
    }

    private void refreshDevices()
    {
        if (DateTime.UtcNow - devicesReadAt < deviceRefresh)
            return;

        devicesReadAt = DateTime.UtcNow;
        networks = findNetworks();
        gpus = GpuAdapters.List();
    }
}
