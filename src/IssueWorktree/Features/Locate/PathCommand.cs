using System.Globalization;
using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Locate;

/// <summary>`path --json` result: the path and the same branch - for the `root` argument of Serena.</summary>
public sealed record PathResult(int Id, string Path, string? Branch, string Root, WorktreeState State);

/// <summary>
/// `path &lt;NNN&gt;`: finds the task worktree by the number in the branch (`issue/NNN-...`) or in
/// the directory name (`NNN-...`). A subtask number (NNN.M) belongs to the tree of task NNN.
/// </summary>
public static class PathCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string? worktreesRoot,
        string number,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (!TryParseNumber(number, out var id))
        {
            Console.Error.WriteLine($"issue-worktree: invalid task number: <{number}> (expected 188 or 188.2)");
            return 1;
        }

        var scanner = new WorktreeScanner(new GitClient(repoRoot, logger), baseBranch);
        var snapshot = await scanner.ReadAsync(worktreesRoot, includeSerena: false, cancellationToken);

        var found = snapshot.Worktrees
            .Where(worktree => !worktree.IsDefault)
            .Where(worktree => worktree.IssueNumber == id || DirectoryStartsWith(worktree.Path, id))
            .ToList();

        if (found.Count == 0)
        {
            Console.Error.WriteLine($"issue-worktree: the worktree of task {id} not found");
            return 3;
        }

        if (found.Count > 1)
        {
            Console.Error.WriteLine($"issue-worktree: task {id} is found in several trees:");
            foreach (var worktree in found)
            {
                Console.Error.WriteLine($"  {worktree.Path}");
            }

            return 3;
        }

        var target = found[0];
        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(
                new PathResult(id, target.Path, target.Branch, target.Path, target.State)));
            return 0;
        }

        ConsoleOutput.Write(ConsoleOutput.Lines(
        [
            $"path={target.Path}",
            $"branch={target.Branch ?? "(detached)"}",
            $"root={target.Path}",
            $"state={WorktreeStateClassifier.ToText(target.State)}",
        ]));
        return 0;
    }

    private static bool TryParseNumber(string text, out int number)
    {
        var value = text.Trim().TrimStart('#');
        var head = value.Split('.')[0];
        return int.TryParse(head, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static bool DirectoryStartsWith(string path, int id)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var prefix = id.ToString(CultureInfo.InvariantCulture);
        return name.Equals(prefix, StringComparison.Ordinal)
               || name.StartsWith(prefix + "-", StringComparison.Ordinal);
    }
}
