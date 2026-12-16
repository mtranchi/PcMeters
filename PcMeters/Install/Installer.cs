using System.Diagnostics;
using Microsoft.Win32;
using PcMeters.Core.Install;
using PcMeters.Core.Settings;
using PcMeters.Settings;

namespace PcMeters.Install;

/// <summary>
/// Lets the downloaded exe install itself for the current user: copy to Local AppData, a Start menu
/// shortcut and an entry in Windows' installed apps. No administrator rights.
/// </summary>
internal static class Installer
{
    public const string UninstallArgument = "--uninstall";

    private const string title = "PC Meters";
    private const string uninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PcMeters";

    private static readonly string folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PcMeters");

    public static readonly string InstalledExe = Path.Combine(folder, "PcMeters.exe");

    private static readonly string shortcut = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "PC Meters.lnk");

    /// <summary>True for the downloaded single file when it is not the installed copy.</summary>
    public static bool CanInstall => decide(installed_: null, declined_: false) == InstallStep.OfferInstall;

#pragma warning disable IL3000 // An empty location is exactly how a single-file program is recognised.
    private static bool isSingleFile => string.IsNullOrEmpty(typeof(Installer).Assembly.Location);
#pragma warning restore IL3000

    private static Version thisVersion => typeof(Installer).Assembly.GetName().Version;

    /// <summary>Asks about installing or updating. True when this copy should now exit.</summary>
    public static bool HandOver(string settingsPath_)
    {
        var settings = AppSettings.Load(settingsPath_);
        var step = decide(installedVersion(), settings.InstallDeclined);
        if (step == InstallStep.Run)
            return false;

        if (step == InstallStep.OpenInstalled)
        {
            start();
            MessageBox.Show("PC Meters is already installed. Look for it by the clock (click ^ if it is hidden).", title);
            return true;
        }

        var answer = step == InstallStep.OfferUpdate
            ? MessageBox.Show($"Update the installed PC Meters to version {thisVersion.ToString(3)}?",
                title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
            : MessageBox.Show("Install PC Meters on this computer?\n\n" +
                "It is added to the Start menu, shows by the clock, and needs no administrator password.\n\n" +
                "Yes: install it\nNo: just run it from here",
                title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer == DialogResult.Cancel)
            return true;

        if (answer == DialogResult.No)
        {
            if (step == InstallStep.OfferInstall)
            {
                settings.InstallDeclined = true;
                settings.Save(settingsPath_);
            }

            return false;
        }

        if (!TryInstall())
            return false;

        start();
        SayInstalled(step == InstallStep.OfferUpdate);
        return true;
    }

    public static void SayInstalled(bool updated_) =>
        MessageBox.Show(updated_
                ? $"PC Meters is updated to version {thisVersion.ToString(3)} and running."
                : "PC Meters is installed and running, by the clock.\n\n" +
                  "It is also in the Start menu, and you can delete the download.",
            title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    /// <summary>Copies this exe into place and registers it. Says why when it cannot.</summary>
    public static bool TryInstall()
    {
        try
        {
            stopOtherCopies();
            Directory.CreateDirectory(folder);
            File.Copy(Environment.ProcessPath, InstalledExe, overwrite: true);
            // The download's "from the internet" mark was already answered for; do not ask again.
            File.Delete(InstalledExe + ":Zone.Identifier");
            createShortcut();
            register();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or System.Runtime.InteropServices.COMException or System.Security.SecurityException)
        {
            Program.Log(exception);
            MessageBox.Show("PC Meters could not be installed, so it will run from here.\n\n" + exception.Message, title);
            return false;
        }
    }

    /// <summary>Run by Windows' "Uninstall" button. Settings are left for a later reinstall.</summary>
    public static void Uninstall()
    {
        if (MessageBox.Show("Remove PC Meters from this computer?", title,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            stopOtherCopies();
            StartupTask.Apply(false, 0);
            File.Delete(shortcut);
            Registry.CurrentUser.DeleteSubKeyTree(uninstallKey, throwOnMissingSubKey: false);
            // A running exe cannot delete itself: a hidden command does it a moment after we exit.
            Process.Start(new ProcessStartInfo("cmd.exe",
                $"/c ping -n 4 127.0.0.1 >nul & del /q \"{InstalledExe}\" & rmdir \"{folder}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            });
        }
        catch (Exception exception)
        {
            Program.Log(exception);
            MessageBox.Show("PC Meters could not be removed completely:\n" + exception.Message, title);
        }
    }

    private static void start() => Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true });

    #region HELPERS

    private static void createShortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var link = shell.CreateShortcut(shortcut);
        link.TargetPath = InstalledExe;
        link.Description = "Performance meters in the tray";
        link.Save();
    }

    private static InstallStep decide(Version installed_, bool declined_)
    {
#if DEBUG
        return InstallStep.Run;
#else
        return InstallRules.Decide(isSingleFile, Environment.ProcessPath, InstalledExe, installed_, thisVersion, declined_);
#endif
    }

    private static Version installedVersion() =>
        File.Exists(InstalledExe) && Version.TryParse(FileVersionInfo.GetVersionInfo(InstalledExe).FileVersion, out var version)
            ? version
            : null;

    private static void register()
    {
        using var key = Registry.CurrentUser.CreateSubKey(uninstallKey);
        key.SetValue("DisplayName", title);
        key.SetValue("DisplayVersion", thisVersion.ToString(3));
        key.SetValue("Publisher", "mtranchi");
        key.SetValue("DisplayIcon", InstalledExe);
        key.SetValue("InstallLocation", folder);
        key.SetValue("UninstallString", $"\"{InstalledExe}\" {UninstallArgument}");
        key.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    // The running copy holds the exe open and would make the new one exit as a second instance.
    private static void stopOtherCopies()
    {
        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == current.Id || process.SessionId != current.SessionId
                    || !process.ProcessName.StartsWith("PcMeters", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    if (process.MainModule.FileVersionInfo.ProductName != title)
                        continue;

                    process.Kill();
                    process.WaitForExit(10_000);
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    Program.Log(exception);
                }
            }
        }
    }

    #endregion // HELPERS
}
