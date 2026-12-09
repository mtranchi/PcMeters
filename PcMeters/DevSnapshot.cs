#if DEBUG
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PcMeters.Core.Meters;
using PcMeters.Core.Settings;
using PcMeters.Dashboard;
using PcMeters.Meters;
using PcMeters.Popup;
using PcMeters.Tray;
using PcMeters.Updates;

namespace PcMeters;

/// <summary>Debug only: writes the readings and pictures of the UI to a folder, to check them without clicking.</summary>
internal static class DevSnapshot
{
    public static void Write(string folder_)
    {
        Directory.CreateDirectory(folder_);
        var settings = new AppSettings();
        using var sampler = new SystemSampler();
        using var processSampler = new ProcessSampler();
        Thread.Sleep(1000);
        sampler.Sample(settings);
        Thread.Sleep(1000);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var snapshot = sampler.Sample(settings);
        var sampleMilliseconds = clock.ElapsedMilliseconds;
        var top = processSampler.Sample();

        var lines = snapshot.Meters.Select(m => $"{m.Id,-18} {m.Label,-18} {m.Percent,6:0.0}  {m.Value}").ToList();
        lines.Add($"sample took {sampleMilliseconds} ms; icon {SystemInformation.SmallIconSize.Width}px");
        lines.AddRange(top.Cpu.Select(p => $"cpu {p.Name} {p.Value:0.0}"));
        lines.AddRange(top.Memory.Select(p => $"mem {p.Name} {Format.Gigabytes(p.Value)} GB"));
        File.WriteAllLines(Path.Combine(folder_, "readings.txt"), lines);

        // Made-up levels for the pictures so every bar is visible, with memory in the red.
        var demo = snapshot.Meters.Select((m, i) => m with { Percent = m.Kind == MeterKind.Memory ? 92 : 20 + i * 9 % 70 }).ToList();
        var alerts = new HashSet<string> { "memory" };
        var size = SystemInformation.SmallIconSize.Width;
        foreach (var (name, warnings) in new[] { ("icon.png", alerts), ("icon-normal.png", new HashSet<string>()) })
        using (var icon = IconRenderer.Draw(demo, warnings, size))
        using (var large = new Bitmap(size * 8, size * 8))
        {
            using var graphics = Graphics.FromImage(large);
            graphics.Clear(Color.FromArgb(32, 32, 32));
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(icon, 0, 0, large.Width, large.Height);
            large.Save(Path.Combine(folder_, name), ImageFormat.Png);
        }

        // The tray icon at 100%, 125% and 150% scaling, enlarged side by side.
        using (var sheet = new Bitmap(520, 192))
        {
            using var graphics = Graphics.FromImage(sheet);
            graphics.Clear(Color.FromArgb(32, 32, 32));
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            var left = 8;
            foreach (var small in new[] { 16, 20, 24 })
            {
                using var icon = IconRenderer.Draw(demo, new HashSet<string>(), small);
                graphics.DrawImage(icon, left, 8, small * 7, small * 7);
                left += small * 7 + 40;
            }

            sheet.Save(Path.Combine(folder_, "small.png"), ImageFormat.Png);
        }

        using var popup = new MeterPopup { Location = new Point(-4000, -4000) };
        popup.Show();
        popup.SetData(snapshot.Meters, alerts, "22.0 / 72.0 GB", top);
        popup.Highlight(1);
        save(popup, Path.Combine(folder_, "popup.png"));

        using var form = new MainForm(settings, new UpdateService());
        form.ShowReadings(snapshot.Meters, alerts);
        form.Show();
        Application.DoEvents();
        save(form, Path.Combine(folder_, "window.png"));
    }

    private static void save(Control control_, string path_)
    {
        using var bitmap = new Bitmap(control_.Width, control_.Height);
        control_.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control_.Size));
        bitmap.Save(path_, ImageFormat.Png);
    }
}
#endif
