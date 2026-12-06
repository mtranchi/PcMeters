using System.Runtime.InteropServices;

namespace PcMeters.Native;

/// <summary>A set of Windows performance counters sampled together (the source Task Manager reads).</summary>
internal sealed class PdhQuery : IDisposable
{
    private const uint formatDouble = 0x00000200;
    private const uint formatNoCap100 = 0x00008000;
    private const uint moreData = 0x800007D2;

    private IntPtr query;

    public PdhQuery()
    {
        check(PdhOpenQueryW(null, IntPtr.Zero, out query), "open query");
    }

    /// <summary>Adds the first of these counters this PC has; IntPtr.Zero when it has none of them.</summary>
    public IntPtr TryAdd(params string[] paths_)
    {
        foreach (var path in paths_)
        {
#if DEBUG
            // Lets a developer see how the app copes on a PC without some counter.
            var missing = Environment.GetEnvironmentVariable("PCMETERS_MISSING");
            if (missing != null && missing.Split(';').Any(path.Contains))
                continue;
#endif
            if (PdhAddEnglishCounterW(query, path, IntPtr.Zero, out var counter) == 0)
                return counter;
        }

        return IntPtr.Zero;
    }

    public void Collect() => PdhCollectQueryData(query);

    /// <summary>The counter's value, or 0 when there is no valid sample yet.</summary>
    public double Value(IntPtr counter_)
    {
        var status = PdhGetFormattedCounterValue(counter_, formatDouble | formatNoCap100, out _, out var value);
        return status == 0 && value.Status <= 1 ? value.Value : 0;
    }

    /// <summary>Every instance of a wildcard counter.</summary>
    public List<(string Instance, double Value)> Values(IntPtr counter_)
    {
        var results = new List<(string, double)>();
        uint size = 0;
        var status = PdhGetFormattedCounterArrayW(counter_, formatDouble | formatNoCap100, ref size, out _, IntPtr.Zero);
        if (status != moreData)
            return results;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            status = PdhGetFormattedCounterArrayW(counter_, formatDouble | formatNoCap100, ref size, out var count, buffer);
            if (status != 0)
                return results;

            var itemSize = Marshal.SizeOf<CounterItem>();
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * itemSize);
                if (item.Value.Status <= 1)
                    results.Add((Marshal.PtrToStringUni(item.Name), item.Value.Value));
            }

            return results;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose()
    {
        if (query != IntPtr.Zero)
            PdhCloseQuery(query);
        query = IntPtr.Zero;
    }

    private static void check(uint status_, string what_)
    {
        if (status_ != 0)
            throw new InvalidOperationException($"Performance counter failed (0x{status_:X8}): {what_}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public IntPtr Name;
        public CounterValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string source_, IntPtr userData_, out IntPtr query_);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query_, string path_, IntPtr userData_, out IntPtr counter_);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query_);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter_, uint format_, out uint type_, out CounterValue value_);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter_, uint format_, ref uint size_, out uint count_, IntPtr buffer_);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query_);
}
