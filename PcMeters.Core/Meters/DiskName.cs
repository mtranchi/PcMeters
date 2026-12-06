namespace PcMeters.Core.Meters;

public record DiskName(int Index, string Label)
{
    /// <summary>Parses a PhysicalDisk counter instance such as "0 C:" ("_Total" returns null).</summary>
    public static DiskName Parse(string instance_)
    {
        var parts = instance_.Split(' ', 2);
        if (!int.TryParse(parts[0], out var index))
            return null;

        return new DiskName(index, parts.Length > 1 ? $"Disk {index} ({parts[1]})" : $"Disk {index}");
    }
}
