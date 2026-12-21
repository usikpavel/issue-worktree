using System.Globalization;
using System.Text.RegularExpressions;

namespace IssueWorktree.Common;

/// <summary>Small facts from git used by several commands: counts, lines, task numbers, paths.</summary>
public static class GitFacts
{
    private static readonly Regex IssueInBranch = new(@"^issue/(\d+)(?:-|$)", RegexOptions.Compiled);

    public static async Task<int> CountAsync(
        GitClient client,
        string range,
        CancellationToken cancellationToken)
    {
        var text = (await client.RunAsync(cancellationToken, "rev-list", "--count", range)).Trim();
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : 0;
    }

    public static List<string> Lines(string text)
        => text.Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .ToList();

    public static int? IssueNumber(string? branch)
    {
        var match = IssueInBranch.Match(branch ?? "");
        return match.Success
               && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    public static bool SamePath(string left, string right)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(left))
            .Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
}
