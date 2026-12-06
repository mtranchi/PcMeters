using System.ComponentModel;
using System.Runtime.InteropServices;

namespace PcMeters.Native;

internal record MemoryState(double TotalBytes, double AvailableBytes, double CommittedBytes, double CommitLimitBytes)
{
    public double UsedBytes => TotalBytes - AvailableBytes;
    public double UsedPercent => TotalBytes <= 0 ? 0 : UsedBytes * 100 / TotalBytes;
}

internal static class SystemMemory
{
    public static MemoryState Read()
    {
        var info = new PerformanceInformation { Size = (uint)Marshal.SizeOf<PerformanceInformation>() };
        if (!K32GetPerformanceInfo(ref info, info.Size))
            throw new Win32Exception();

        double page = info.PageSize;
        return new MemoryState(
            info.PhysicalTotal * page,
            info.PhysicalAvailable * page,
            info.CommitTotal * page,
            info.CommitLimit * page);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInformation
    {
        public uint Size;
        public nuint CommitTotal;
        public nuint CommitLimit;
        public nuint CommitPeak;
        public nuint PhysicalTotal;
        public nuint PhysicalAvailable;
        public nuint SystemCache;
        public nuint KernelTotal;
        public nuint KernelPaged;
        public nuint KernelNonpaged;
        public nuint PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool K32GetPerformanceInfo(ref PerformanceInformation info_, uint size_);
}
