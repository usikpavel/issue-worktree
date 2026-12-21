using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;

namespace IssueWorktree.Features.Merge;

/// <summary>`merge`: exit code 2 - a precondition failed or a conflict, exit code 3 - no task tree.</summary>
public static class MergeCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string number,
        bool allowBehind,
        bool dryRun,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var service = new MergeService(new GitClient(repoRoot, logger), baseBranch);

        MergeResult result;
        try
        {
            result = await service.MergeAsync(
                number, allowBehind, showAllowBehindHint: true, dryRun, cancellationToken);
        }
        catch (MergeException ex)
        {
            Console.Error.WriteLine($"issue-worktree: {ex.Message}");
            return ex.Code;
        }

        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(result));
        }
        else
        {
            var lines = new List<string>
            {
                $"branch={result.Branch}",
                $"base={result.BaseBranch}",
                $"ahead={result.Ahead} behind={result.Behind}",
                $"merge={(result.AlreadyMerged ? "already" : result.DryRun ? "dry-run" : "done")}",
            };

            if (result.MergeCommit.Length > 0)
            {
                lines.Add($"commit={result.MergeCommit}");
            }

            ConsoleOutput.Write(ConsoleOutput.Lines(lines));
        }

        return 0;
    }
}
