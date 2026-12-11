using System.Text.RegularExpressions;

namespace AgentRelease.Utils;

public static class Utils
{
    internal static string ExtractMinorVersion(string releaseBranch)
    {
        var match = Regex.Match(
            releaseBranch,
            @"^(?:refs/heads/)?release/release-[0-9]+\.([0-9]+)(?:-[^/]+)?$",
            RegexOptions.NonBacktracking,
            TimeSpan.FromSeconds(1));
        if (!match.Success)
        {
            throw new ArgumentException(
                "Release branch must match 'release/release-<major>.<minor>[-suffix]'.",
                nameof(releaseBranch));
        }

        return match.Groups[1].Value;
    }
}