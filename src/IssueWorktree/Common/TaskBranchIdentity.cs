using System.Globalization;
using System.Text.RegularExpressions;

namespace IssueWorktree.Common;

/// <summary>The tree of task NNN holds the branch of another task: the directory number and the branch number differ.</summary>
public sealed record TaskBranchMismatch(int Requested, int Actual, string Branch, string Path);

/// <summary>
/// The task number in the checked-out branch (`issue/NNN-...`) and in the worktree directory name
/// (`NNN-...`): git does not keep a link "the branch was created from this tree", so the only sign of
/// ownership is the naming convention. When one half is missing (a differently named directory, a
/// branch that is not `issue/...`), no mismatch is reported - the tool does not guess.
/// </summary>
public static class TaskBranchIdentity
{
    private static readonly Regex TaskInDirectory = new(@"^(\d+)(?:-|$)", RegexOptions.Compiled);

    /// <summary>The task number in the worktree directory name; null - the directory is not named by number.</summary>
    public static int? DirectoryNumber(string path)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var match = TaskInDirectory.Match(name);
        return match.Success
               && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    /// <summary>
    /// Mismatch: the checked-out branch belongs to another task. Null - everything matches or cannot be determined.
    /// </summary>
    public static TaskBranchMismatch? Find(int requested, string branch, string path)
    {
        var actual = GitFacts.IssueNumber(branch);
        if (actual is null || actual == requested)
        {
            return null;
        }

        return new TaskBranchMismatch(requested, actual.Value, branch, path);
    }
}
