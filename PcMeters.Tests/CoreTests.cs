using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Core.Startup;

namespace PcMeters.Tests;

public class CoreTests
{
    [Fact]
    public void Alert_WaitsForTheValueToStayHigh_AndClearsAtOnce()
    {
        var tracker = new AlertTracker();
        var start = new DateTime(2026, 1, 1);
        var sustain = TimeSpan.FromSeconds(5);

        Assert.False(tracker.Update(95, 90, sustain, start));
        Assert.False(tracker.Update(95, 90, sustain, start.AddSeconds(4)));
        Assert.True(tracker.Update(90, 90, sustain, start.AddSeconds(5)));
        Assert.False(tracker.Update(89, 90, sustain, start.AddSeconds(6)));
        Assert.False(tracker.Update(95, 90, sustain, start.AddSeconds(7)));
    }

    [Theory]
    [InlineData(8, 40)]
    [InlineData(8, 16)]
    [InlineData(1, 40)]
    [InlineData(12, 24)]
    public void Bars_StayInsideTheIcon_AndDoNotOverlap(int count_, int width_)
    {
        var slots = BarLayout.Compute(count_, width_);

        Assert.Equal(count_, slots.Count);
        Assert.True(slots[0].X >= 0);
        Assert.True(slots[^1].X + slots[^1].Width <= width_);
        for (var i = 1; i < slots.Count; i++)
            Assert.True(slots[i].X >= slots[i - 1].X + slots[i - 1].Width);
    }

    [Fact]
    public void Bars_PointingFindsTheRightOne()
    {
        var slots = BarLayout.Compute(8, 40);

        for (var i = 0; i < slots.Count; i++)
            Assert.Equal(i, BarLayout.IndexAt(8, 40, slots[i].X + 1));

        Assert.Equal(0, BarLayout.IndexAt(8, 40, -20));
        Assert.Equal(7, BarLayout.IndexAt(8, 40, 90));
        Assert.Equal(-1, BarLayout.IndexAt(0, 40, 5));
    }

    [Fact]
    public void Gpu_SumsProcessesPerEngine_ThenTakesTheBusiestEngine()
    {
        var usage = GpuUsage.BusiestEngineByAdapter(new[]
        {
            ("pid_1_luid_0x00000000_0x0000ABCD_phys_0_eng_0_engtype_3D", 20d),
            ("pid_2_luid_0x00000000_0x0000ABCD_phys_0_eng_0_engtype_3D", 15d),
            ("pid_1_luid_0x00000000_0x0000ABCD_phys_0_eng_1_engtype_Copy", 30d),
            ("pid_1_luid_0x00000000_0x00001111_phys_0_eng_0_engtype_3D", 5d),
            ("garbage", 99d)
        });

        Assert.Equal(35, usage[0xABCD]);
        Assert.Equal(5, usage[0x1111]);
        Assert.Equal(2, usage.Count);
    }

    [Fact]
    public void Disk_NamesComeFromTheCounterInstance()
    {
        Assert.Equal(new DiskName(0, "Disk 0 (C:)"), DiskName.Parse("0 C:"));
        Assert.Equal(new DiskName(2, "Disk 2"), DiskName.Parse("2"));
        Assert.Null(DiskName.Parse("_Total"));
    }

    [Theory]
    [InlineData("Wi-Fi", false)]
    [InlineData("Ethernet 2", false)]
    [InlineData("Wi-Fi-QoS Packet Scheduler-0000", true)]
    [InlineData("Wi-Fi-Native WiFi Filter Driver-0000", true)]
    public void Network_DriverLayersAreNotSeparateAdapters(string name_, bool layer_)
    {
        Assert.Equal(layer_, NetworkName.IsDriverLayer(name_));
    }

    [Fact]
    public void Processes_AreAddedUpByProgram()
    {
        var top = TopProcesses.Rank(new[] { ("a:1", 1d), ("b", 3d), ("b#1", 2d), ("a:3", 7d), ("Idle:0", 900d), ("_Total", 999d) }, 2);

        Assert.Equal(new[] { new ProcessUse("a", 8), new ProcessUse("b", 5) }, top);
    }

    [Theory]
    [InlineData(0.25, "250 Kbps")]
    [InlineData(12.34, "12.3 Mbps")]
    [InlineData(1500, "1.5 Gbps")]
    public void Speeds_ReadNaturally(double megabits_, string expected_)
    {
        Assert.Equal(expected_, Format.Speed(megabits_));
    }

    [Fact]
    public void Settings_RoundTrip_ClampBadNumbers_AndSurviveAGarbageFile()
    {
        var folder = Directory.CreateTempSubdirectory("pcmeters");
        var path = Path.Combine(folder.FullName, "settings.json");
        try
        {
            var settings = new AppSettings { CpuWarnPercent = 500, MemoryWarnPercent = 70 };
            settings.HiddenMeters.Add("gpu:1");
            settings.Save(path);

            var loaded = AppSettings.Load(path);
            Assert.Equal(100, loaded.CpuWarnPercent);
            Assert.Equal(70, loaded.MemoryWarnPercent);
            Assert.Contains("gpu:1", loaded.HiddenMeters);

            File.WriteAllText(path, "not json");
            Assert.Equal(85, AppSettings.Load(path).MemoryWarnPercent);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void StartupTask_IsDelayed_RunsOnBattery_AndNeverTimesOut()
    {
        var xml = StartupTaskXml.Build(@"PC\me", @"C:\Apps & Things\PcMeters.exe", 60);

        Assert.Contains("<Delay>PT60S</Delay>", xml);
        Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml);
        Assert.Contains("Apps &amp; Things", xml);
    }
}
