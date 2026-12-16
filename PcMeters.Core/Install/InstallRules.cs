namespace PcMeters.Core.Install;

public enum InstallStep
{
    /// <summary>Just run from where we are.</summary>
    Run,
    OfferInstall,
    OfferUpdate,
    /// <summary>This download is no newer than the installed copy: use that one.</summary>
    OpenInstalled
}

/// <summary>What a freshly started copy should do about installing itself.</summary>
public static class InstallRules
{
    /// <param name="selfContainedFile_">Only the single-file download can be installed by copying itself.</param>
    /// <param name="installed_">Version of the installed copy, or null when there is none.</param>
    public static InstallStep Decide(bool selfContainedFile_, string runningExe_, string installedExe_,
        Version installed_, Version running_, bool declined_)
    {
        if (!selfContainedFile_ || string.Equals(runningExe_, installedExe_, StringComparison.OrdinalIgnoreCase))
            return InstallStep.Run;

        if (installed_ != null)
            return running_ > installed_ ? InstallStep.OfferUpdate : InstallStep.OpenInstalled;

        return declined_ ? InstallStep.Run : InstallStep.OfferInstall;
    }
}
