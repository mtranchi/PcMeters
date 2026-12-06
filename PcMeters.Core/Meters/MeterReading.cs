namespace PcMeters.Core.Meters;

public enum MeterKind
{
    Cpu,
    Memory,
    Disk,
    NetworkIn,
    NetworkOut,
    Gpu
}

/// <summary>One bar. Percent is the bar height (0-100); Value is the text shown in the popup.</summary>
public record MeterReading(string Id, string Label, MeterKind Kind, double Percent, string Value);
