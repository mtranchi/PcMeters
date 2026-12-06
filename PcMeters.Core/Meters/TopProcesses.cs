namespace PcMeters.Core.Meters;

public record ProcessUse(string Name, double Value);

public static class TopProcesses
{
    /// <summary>
    /// Adds up all copies of a program and returns the biggest. Copies are named "chrome:123" by
    /// newer Windows counters and "chrome#1" by the older ones.
    /// </summary>
    public static IReadOnlyList<ProcessUse> Rank(IEnumerable<(string Instance, double Value)> samples_, int take_)
    {
        return samples_
            .Select(s => (Name: s.Instance.Split(':', '#')[0], s.Value))
            .Where(s => s.Name is not ("_Total" or "Idle"))
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessUse(g.Key, g.Sum(s => s.Value)))
            .OrderByDescending(p => p.Value)
            .Take(take_)
            .ToList();
    }
}
