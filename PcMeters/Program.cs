using PcMeters.Install;
using PcMeters.Settings;
using PcMeters.Tray;

namespace PcMeters;

internal static class Program
{
    private static readonly string dataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PcMeters");

    private static readonly string logPath = Path.Combine(dataFolder, "errors.log");

    public static readonly string SettingsPath = Path.Combine(dataFolder, "settings.json");

    public static void Log(Exception exception_)
    {
        try
        {
            Directory.CreateDirectory(dataFolder);
            // Keep the log small: an error that repeats every second must not fill the disk.
            if (File.Exists(logPath) && new FileInfo(logPath).Length > 256 * 1024)
                File.Delete(logPath);
            File.AppendAllText(logPath, $"{DateTime.Now:u} {exception_}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }

    [STAThread]
    private static void Main(string[] args_)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject as Exception);
        ApplicationConfiguration.Initialize();

#if DEBUG
        if (args_ is ["--snapshot", var folder])
        {
            DevSnapshot.Write(folder);
            return;
        }

        // Debug only: one real update check, printed, to prove the call against GitHub.
        if (args_ is ["--update-check"])
        {
            var service = new PcMeters.Updates.UpdateService();
            service.CheckAsync().GetAwaiter().GetResult();
            Console.Error.WriteLine($"{service.State}: {service.StatusText}");
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "pcmeters-update-check.txt"), $"{service.State}: {service.StatusText}");
            return;
        }
#endif

        // Used when Windows would not allow a delayed logon task.
        if (args_ is [StartupTask.DelayArgument, var delay] && int.TryParse(delay, out var seconds))
            Thread.Sleep(TimeSpan.FromSeconds(Math.Clamp(seconds, 0, 3600)));

        if (args_ is [Installer.UninstallArgument])
        {
            Installer.Uninstall();
            return;
        }

        // Before the one-instance check: a newer download has to be able to replace a running copy.
        try
        {
            if (Installer.HandOver(SettingsPath))
                return;
        }
        catch (Exception exception)
        {
            Log(exception);
        }

        using var single = new Mutex(true, @"Local\PcMeters", out var first);
        if (!first)
            return;

        try
        {
            var app = new TrayApp();
            Application.Run(app);
            if (app.RestartAs != null)
            {
                // Let go of the one-instance lock first, or the installed copy would exit at once.
                single.Dispose();
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app.RestartAs) { UseShellExecute = true });
                Installer.SayInstalled(updated_: false);
            }
        }
        catch (Exception exception)
        {
            Log(exception);
            MessageBox.Show("PC Meters could not start:\n" + exception.Message, "PC Meters");
        }
    }
}
