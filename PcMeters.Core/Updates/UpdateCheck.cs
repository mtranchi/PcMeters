using System.Text.Json;

namespace PcMeters.Core.Updates;

/// <summary>The newest published release, as read from GitHub.</summary>
public sealed record ReleaseInfo(Version Version, string Tag, string PageUrl);

/// <summary>Pure rules for the update check: what to ask, how to read the answer, when a check is due.</summary>
public static class UpdateCheck
{
    /// <summary>The only address the program ever contacts. GitHub's "latest" skips drafts and pre-releases.</summary>
    public const string LatestReleaseApi = "https://api.github.com/repos/mtranchi/PcMeters/releases/latest";

    /// <summary>A release page is only opened when it lives here.</summary>
    public const string ReleasePagePrefix = "https://github.com/mtranchi/PcMeters/releases/";

    /// <summary>How often the automatic check repeats while the program keeps running (it also checks once at start).</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    /// <summary>Reads GitHub's answer. Null when it is not a release this program understands.</summary>
    public static ReleaseInfo ParseRelease(string json_)
    {
        try
        {
            using var document = JsonDocument.Parse(json_);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("tag_name", out var tagElement) || tagElement.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("html_url", out var urlElement) || urlElement.ValueKind != JsonValueKind.String)
                return null;

            var tag = tagElement.GetString();
            var url = urlElement.GetString();
            if (!TryParseVersion(tag, out var version) || !url.StartsWith(ReleasePagePrefix, StringComparison.Ordinal))
                return null;

            return new ReleaseInfo(version, tag, url);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads "v1.2.3", "1.2.3" or "1.2.3+abc123" (the form the build stamps on the program).</summary>
    public static bool TryParseVersion(string text_, out Version version_)
    {
        version_ = null;
        if (string.IsNullOrWhiteSpace(text_))
            return false;

        var text = text_.Trim().TrimStart('v', 'V');
        var cut = text.IndexOfAny(new[] { '+', '-' });
        if (cut >= 0)
            text = text[..cut];

        // "1.2" and "1.2.3.4" are fine; a bare "1" is not a version tag.
        if (!text.Contains('.') || !Version.TryParse(text, out var parsed))
            return false;

        // 1.0 and 1.0.0.0 are the same release, but Version.CompareTo ranks a missing part below zero.
        version_ = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0));
        return true;
    }

    public static bool IsNewer(Version latest_, Version current_) => latest_ > current_;
}
