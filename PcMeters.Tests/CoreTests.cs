using System.Drawing;
using PcMeters.Core.Install;
using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Core.Startup;
using PcMeters.Core.Updates;

namespace PcMeters.Tests;

public class CoreTests
{
    [Theory]
    // single file, running from, installed version, this version, declined, expected
    [InlineData(true, @"C:\dl\PcMeters-x64.exe", null, "1.2", false, InstallStep.OfferInstall)]
    [InlineData(true, @"C:\dl\PcMeters-x64.exe", null, "1.2", true, InstallStep.Run)]
    [InlineData(true, @"C:\dl\PcMeters-x64.exe", "1.1", "1.2", true, InstallStep.OfferUpdate)]
    [InlineData(true, @"C:\dl\PcMeters-x64.exe", "1.2", "1.2", false, InstallStep.OpenInstalled)]
    [InlineData(true, @"C:\dl\PcMeters-x64.exe", "1.3", "1.2", false, InstallStep.OpenInstalled)]
    [InlineData(true, @"c:\APP\pcmeters.exe", "1.2", "1.2", false, InstallStep.Run)]
    [InlineData(false, @"C:\dev\PcMeters.exe", null, "1.2", false, InstallStep.Run)]
    public void Install_IsOfferedOnlyWhereItMakesSense(bool singleFile_, string running_, string installed_,
        string version_, bool declined_, InstallStep expected_)
    {
        var step = InstallRules.Decide(singleFile_, running_, @"C:\app\PcMeters.exe",
            installed_ == null ? null : Version.Parse(installed_), Version.Parse(version_), declined_);

        Assert.Equal(expected_, step);
    }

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

    [Fact]
    public void Warnings_CoverCpuMemoryAndEachGpu_WithALongerWaitForGpus()
    {
        var warnings = new Warnings();
        var settings = new AppSettings();
        var start = new DateTime(2026, 1, 1);
        MeterReading[] meters =
        [
            new("cpu", "CPU", MeterKind.Cpu, 99, ""), new("memory", "Memory", MeterKind.Memory, 99, ""),
            new("disk:0", "Disk 0", MeterKind.Disk, 100, ""), new("gpu:0", "GPU 0", MeterKind.Gpu, 10, ""),
            new("gpu:1", "GPU 1", MeterKind.Gpu, 99, "")
        ];

        Assert.Empty(warnings.Update(meters, settings, start));
        Assert.Equal(["cpu", "memory"], warnings.Update(meters, settings, start.AddSeconds(5)).Order());
        Assert.Equal(["cpu", "memory"], warnings.Update(meters, settings, start.AddSeconds(59)).Order());
        Assert.Equal(["cpu", "gpu:1", "memory"], warnings.Update(meters, settings, start.AddSeconds(60)).Order());
    }

    [Fact]
    public void Warnings_HiddenMetersShowOnlyWhileTheyWarn()
    {
        MeterReading[] meters = [new("cpu", "CPU", MeterKind.Cpu, 99, ""), new("gpu:0", "GPU 0", MeterKind.Gpu, 0, "")];
        var hidden = new HashSet<string> { "cpu", "gpu:0" };

        Assert.Empty(Warnings.Shown(meters, hidden, new HashSet<string>()));
        Assert.Equal("cpu", Assert.Single(Warnings.Shown(meters, hidden, new HashSet<string> { "cpu" })).Id);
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

    [Theory]
    [InlineData("v1.2.3", 1, 2, 3, 0)]
    [InlineData("1.2.3+abc123", 1, 2, 3, 0)]
    [InlineData("v2.0", 2, 0, 0, 0)]
    [InlineData("1.0.0-beta.1", 1, 0, 0, 0)]
    public void Update_ReadsVersionTags(string text_, int major_, int minor_, int build_, int revision_)
    {
        Assert.True(UpdateCheck.TryParseVersion(text_, out var version));
        Assert.Equal(new Version(major_, minor_, build_, revision_), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("7")]
    public void Update_RejectsTagsThatAreNotVersions(string text_)
    {
        Assert.False(UpdateCheck.TryParseVersion(text_, out _));
    }

    [Fact]
    public void Update_NewerMeansStrictlyNewer_AndShortFormsAreEqual()
    {
        UpdateCheck.TryParseVersion("1.0", out var shortForm);
        UpdateCheck.TryParseVersion("1.0.0.0", out var longForm);
        UpdateCheck.TryParseVersion("1.0.1", out var patch);

        Assert.False(UpdateCheck.IsNewer(shortForm, longForm));
        Assert.True(UpdateCheck.IsNewer(patch, longForm));
        Assert.False(UpdateCheck.IsNewer(longForm, patch));
    }

    [Fact]
    public void Update_ParsesAReleaseAnswer_AndRefusesOtherPagesAndGarbage()
    {
        var good = UpdateCheck.ParseRelease(
            "{\"tag_name\":\"v1.1.0\",\"html_url\":\"https://github.com/mtranchi/PcMeters/releases/tag/v1.1.0\",\"other\":1}");
        Assert.NotNull(good);
        Assert.Equal(new Version(1, 1, 0, 0), good.Version);

        Assert.Null(UpdateCheck.ParseRelease(
            "{\"tag_name\":\"v1.1.0\",\"html_url\":\"https://evil.example/releases/tag/v1.1.0\"}"));
        Assert.Null(UpdateCheck.ParseRelease("{\"tag_name\":\"v1.1.0\"}"));
        Assert.Null(UpdateCheck.ParseRelease("[]"));
        Assert.Null(UpdateCheck.ParseRelease("not json"));
    }

    [Fact]
    public void Update_CheckIsOffByDefault()
    {
        Assert.False(new AppSettings().CheckForUpdates);
    }

    // Taskbar at the bottom: icon at x 990-1014, y 1040-1080; readout above it, y 740-1030.
    [Theory]
    [InlineData(1000, 800, true)]    // on the readout
    [InlineData(1000, 1035, true)]   // crossing the gap, in line with the icon
    [InlineData(1100, 1035, false)]  // in the gap but beside the icon (a neighbouring tray icon)
    [InlineData(1000, 100, false)]   // above the readout
    [InlineData(1200, 800, false)]   // right of the readout
    [InlineData(1000, 1085, false)]  // below the icon
    public void Hover_TaskbarAtTheBottom(int x_, int y_, bool open_)
    {
        var icon = new Rectangle(990, 1040, 24, 40);
        var popup = new Rectangle(880, 740, 270, 290);

        Assert.Equal(open_, HoverZone.KeepsPopupOpen(icon, popup, new Point(x_, y_)));
    }

    // Taskbar on the right: icon at x 1890-1920, y 500-530; readout to its left, x 1600-1870.
    [Theory]
    [InlineData(1880, 510, true)]    // crossing the gap, in line with the icon
    [InlineData(1880, 560, false)]   // in the gap but below the icon's row
    [InlineData(1700, 400, true)]    // on the readout
    public void Hover_TaskbarOnTheRight(int x_, int y_, bool open_)
    {
        var icon = new Rectangle(1890, 500, 30, 30);
        var popup = new Rectangle(1600, 300, 270, 300);

        Assert.Equal(open_, HoverZone.KeepsPopupOpen(icon, popup, new Point(x_, y_)));
    }
}
