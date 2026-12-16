using System.Text.Json;

namespace PcMeters.Core.Settings;

public class AppSettings
{
    public HashSet<string> HiddenMeters { get; set; } = new();
    public int CpuWarnPercent { get; set; } = 90;
    public int MemoryWarnPercent { get; set; } = 85;
    public int WarnAfterSeconds { get; set; } = 5;
    public int GpuWarnPercent { get; set; } = 90;

    /// <summary>Longer than the CPU and memory wait: short GPU bursts are ordinary, a miner does not stop.</summary>
    public int GpuWarnAfterSeconds { get; set; } = 60;

    public int DownloadMbps { get; set; } = 300;
    public int UploadMbps { get; set; } = 20;
    public bool StartWithWindows { get; set; } = true;
    public int StartDelaySeconds { get; set; } = 60;

    /// <summary>Off by default: the program contacts nothing unless this is ticked or "Check now" is pressed.</summary>
    public bool CheckForUpdates { get; set; }

    /// <summary>The download was run without installing, so do not ask at every start.</summary>
    public bool InstallDeclined { get; set; }

    /// <summary>The icon has been put beside the clock (or the user had already chosen); never again.</summary>
    public bool TrayIconPlaced { get; set; }

    public int? WindowLeft { get; set; }
    public int? WindowTop { get; set; }
    public int? WindowWidth { get; set; }
    public int? WindowHeight { get; set; }

    /// <summary>Returns the saved settings, or defaults when there is no readable file.</summary>
    public static AppSettings Load(string path_)
    {
        if (!File.Exists(path_))
            return new AppSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path_)) ?? new AppSettings();
            settings.clamp();
            return settings;
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(string path_)
    {
        clamp();
        Directory.CreateDirectory(Path.GetDirectoryName(path_));
        var temporary = path_ + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, path_, overwrite: true);
    }

    private void clamp()
    {
        HiddenMeters ??= new HashSet<string>();
        CpuWarnPercent = Math.Clamp(CpuWarnPercent, 1, 100);
        MemoryWarnPercent = Math.Clamp(MemoryWarnPercent, 1, 100);
        WarnAfterSeconds = Math.Clamp(WarnAfterSeconds, 0, 600);
        GpuWarnPercent = Math.Clamp(GpuWarnPercent, 1, 100);
        GpuWarnAfterSeconds = Math.Clamp(GpuWarnAfterSeconds, 0, 600);
        DownloadMbps = Math.Clamp(DownloadMbps, 1, 100_000);
        UploadMbps = Math.Clamp(UploadMbps, 1, 100_000);
        StartDelaySeconds = Math.Clamp(StartDelaySeconds, 0, 3600);
    }
}
