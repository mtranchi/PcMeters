using PcMeters.Core.Meters;
using PcMeters.Native;

namespace PcMeters.Meters;

internal record ProcessTop(IReadOnlyList<ProcessUse> Cpu, IReadOnlyList<ProcessUse> Memory);

/// <summary>Which programs are using the most. Only runs while the popup is open.</summary>
internal sealed class ProcessSampler : IDisposable
{
    private readonly PdhQuery query = new();
    private readonly IntPtr cpu;
    private readonly IntPtr memory;

    public ProcessSampler()
    {
        // "Process V2" is newer than some supported Windows versions; "Process" is the older form.
        cpu = query.TryAdd(@"\Process V2(*)\% Processor Time", @"\Process(*)\% Processor Time");
        memory = query.TryAdd(@"\Process V2(*)\Working Set - Private", @"\Process(*)\Working Set - Private");
        query.Collect();
    }

    public ProcessTop Sample()
    {
        query.Collect();
        // The CPU counter is per logical processor (one busy core = 100); scale to the whole machine.
        var cpuValues = values(cpu).Select(v => (v.Instance, v.Value / Environment.ProcessorCount));
        return new ProcessTop(TopProcesses.Rank(cpuValues, 3), TopProcesses.Rank(values(memory), 3));
    }

    public void Dispose() => query.Dispose();

    private List<(string Instance, double Value)> values(IntPtr counter_) =>
        counter_ == IntPtr.Zero ? new List<(string, double)>() : query.Values(counter_);
}
