using System.Diagnostics;
using System.Net;
using System.Reflection;
using PcMeters.Core.Updates;

namespace PcMeters.Updates;

internal enum UpdateState
{
    Unknown,
    Checking,
    UpToDate,
    Available,
    Failed
}

/// <summary>
/// Asks GitHub whether a newer release exists. It never downloads or runs anything: an update is the
/// owner opening the release page. The only data sent is what any web request carries (the IP address
/// and the program name and version in the User-Agent); nothing identifies the PC or the person.
/// </summary>
internal sealed class UpdateService
{
    private HttpClient http;

    public UpdateService()
    {
        Current = currentVersion();
    }

    /// <summary>Raised on the UI thread whenever <see cref="State"/> changes.</summary>
    public event Action Changed;

    public Version Current { get; }
    public UpdateState State { get; private set; }
    public ReleaseInfo Latest { get; private set; }
    public string Problem { get; private set; }

    /// <summary>One line for the settings page.</summary>
    public string StatusText => State switch
    {
        UpdateState.Checking => "Checking…",
        UpdateState.UpToDate => $"You have the newest version ({Current.ToString(3)}).",
        UpdateState.Available => $"Version {Latest.Version.ToString(3)} is available (you have {Current.ToString(3)}).",
        UpdateState.Failed => "Could not check: " + Problem,
        _ => $"This is version {Current.ToString(3)}."
    };

    /// <summary>Asks GitHub. Safe to call while a check is already running; the second call does nothing.</summary>
    public async Task CheckAsync()
    {
        if (State == UpdateState.Checking)
            return;

        set(UpdateState.Checking);
        try
        {
            using var response = await client().GetAsync(UpdateCheck.LatestReleaseApi);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                fail("no release has been published yet.");
                return;
            }

            if (!response.IsSuccessStatusCode)
            {
                fail($"GitHub answered {(int)response.StatusCode}.");
                return;
            }

            var release = UpdateCheck.ParseRelease(await response.Content.ReadAsStringAsync());
            if (release == null)
            {
                fail("the answer was not a release this version understands.");
                return;
            }

            Latest = release;
            set(UpdateCheck.IsNewer(release.Version, Current) ? UpdateState.Available : UpdateState.UpToDate);
        }
        catch (HttpRequestException)
        {
            fail("no connection to github.com.");
        }
        catch (TaskCanceledException)
        {
            fail("github.com did not answer in time.");
        }
        catch (Exception exception)
        {
            Program.Log(exception);
            fail("something went wrong (see errors.log).");
        }
    }

    /// <summary>Opens the release page in the browser; refuses any address that is not this project's.</summary>
    public void OpenReleasePage()
    {
        if (Latest == null || !Latest.PageUrl.StartsWith(UpdateCheck.ReleasePagePrefix, StringComparison.Ordinal))
            return;

        try
        {
            Process.Start(new ProcessStartInfo(Latest.PageUrl) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            Program.Log(exception);
        }
    }

    #region HELPERS

    private HttpClient client()
    {
        if (http != null)
            return http;

        http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("PcMeters/" + Current.ToString(3));
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return http;
    }

    private static Version currentVersion()
    {
        var assembly = typeof(UpdateService).Assembly;
        var stamped = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (UpdateCheck.TryParseVersion(stamped, out var version))
            return version;

        return assembly.GetName().Version ?? new Version(0, 0, 0, 0);
    }

    private void fail(string problem_)
    {
        Problem = problem_;
        set(UpdateState.Failed);
    }

    private void set(UpdateState state_)
    {
        State = state_;
        Changed?.Invoke();
    }

    #endregion // HELPERS
}
