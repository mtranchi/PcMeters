using System.Runtime.InteropServices;

namespace PcMeters.Native;

internal record GpuAdapter(long Luid, string Maker);

/// <summary>The real graphics adapters in DXGI order, which supplies the GPU 0 / GPU 1 numbering.</summary>
internal static unsafe class GpuAdapters
{
    private const uint softwareFlag = 2;
    private const uint microsoftVendor = 0x1414;

    public static List<GpuAdapter> List()
    {
        var adapters = new List<GpuAdapter>();
        var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
        if (CreateDXGIFactory1(ref factoryId, out var factory) < 0)
            return adapters;

        try
        {
            // vtable slot 12 = IDXGIFactory1::EnumAdapters1, slot 10 = IDXGIAdapter1::GetDesc1
            var enumerate = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)(*(void***)factory)[12];
            for (uint i = 0; ; i++)
            {
                IntPtr adapter;
                if (enumerate(factory, i, &adapter) < 0)
                    break;

                var describe = (delegate* unmanaged[Stdcall]<IntPtr, AdapterDescription*, int>)(*(void***)adapter)[10];
                AdapterDescription description;
                if (describe(adapter, &description) >= 0
                    && (description.Flags & softwareFlag) == 0
                    && description.VendorId != microsoftVendor)
                {
                    var luid = ((long)(uint)description.LuidHigh << 32) | description.LuidLow;
                    adapters.Add(new GpuAdapter(luid, makerName(description.VendorId, new string(description.Description))));
                }

                Marshal.Release(adapter);
            }
        }
        finally
        {
            Marshal.Release(factory);
        }

        return adapters;
    }

    private static string makerName(uint vendorId_, string description_) => vendorId_ switch
    {
        0x10DE => "NVIDIA",
        0x8086 => "Intel",
        0x1002 => "AMD",
        0x5143 or 0x4D4F4351 => "Qualcomm",
        _ => description_.Split(' ')[0]
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterDescription
    {
        public fixed char Description[128];
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId_, out IntPtr factory_);
}
