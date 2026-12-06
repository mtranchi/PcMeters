using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using PcMeters.Core.Startup;

namespace PcMeters.Settings;

/// <summary>
/// "Start with Windows", from wherever the program is. Uses a delayed logon task; a PC whose policy
/// forbids that gets an ordinary Run entry and the program waits by itself. No administrator rights.
/// </summary>
internal static class StartupTask
{
    public const string DelayArgument = "--startup-delay";

    private const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string runName = "PcMeters";

    // Per user: scheduled task names are shared by everyone who uses the PC.
    private static readonly string taskName = $"PcMeters ({Environment.UserName})";

    public static void Apply(bool enabled_, int delaySeconds_)
    {
#if DEBUG
        // A build run from the source tree must not register itself to start with Windows.
        return;
#else
        var exe = Environment.ProcessPath;
        if (!enabled_)
        {
            run($"/delete /tn \"{taskName}\" /f");
            setRunEntry(null);
            return;
        }

        // Opened straight out of a zip: that copy is temporary, so leave any real one registered.
        if (exe.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            return;

        if (createTask(exe, delaySeconds_))
            setRunEntry(null);
        else
            setRunEntry($"\"{exe}\" {DelayArgument} {delaySeconds_}");
#endif
    }

#if !DEBUG
    private static bool createTask(string exe_, int delaySeconds_)
    {
        var xmlPath = Path.Combine(Path.GetTempPath(), "PcMeters-startup.xml");
        var user = $"{Environment.UserDomainName}\\{Environment.UserName}";
        File.WriteAllText(xmlPath, StartupTaskXml.Build(user, exe_, delaySeconds_), Encoding.Unicode);
        try
        {
            return run($"/create /tn \"{taskName}\" /xml \"{xmlPath}\" /f");
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    private static bool run(string arguments_)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("schtasks.exe", arguments_)
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void setRunEntry(string command_)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runKey);
        if (command_ == null)
            key.DeleteValue(runName, throwOnMissingValue: false);
        else
            key.SetValue(runName, command_);
    }
#endif
}
