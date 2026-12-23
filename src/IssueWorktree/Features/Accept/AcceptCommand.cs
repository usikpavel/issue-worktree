using Issues.Core.Features.Locate;
using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Close;
using IssueWorktree.Features.Merge;

namespace IssueWorktree.Features.Accept;

public sealed record AcceptResult(MergeResult Merge, CloseResult? Close, DoneMoveResult? Done);

/// <summary>
/// `accept`: the post-review ritual - merge the branch into the base and remove the workspace.
/// `--keep-worktree` stops after the merge; `--dry-run` runs only the merge checks.
/// </summary>
public static class AcceptCommand
{
    /// <summary>
    /// The task is already merged and the tree is removed: a failed file move is not rolled back,
    /// so the message names the exact command that finishes the job.
    /// </summary>
    internal static string DoneMoveFailure(string number, Exception exception) =>
        $"issue-worktree: the task is merged and the tree is removed, but the file did not move to Done: {exception.Message}"
        + Environment.NewLine
        + $"issue-worktree: move it manually: issues move {number} --tree default --to Done";

    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string number,
        bool keepWorktree,
        bool discardTemp,
        bool dryRun,
        bool done,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (done && (dryRun || keepWorktree))
        {
            Console.Error.WriteLine("issue-worktree: --done cannot be combined with --dry-run or --keep-worktree");
            return 1;
        }

        var mergeService = new MergeService(new GitClient(repoRoot, logger), baseBranch);

        MergeResult merge;
        try
        {
            merge = await mergeService.MergeAsync(
                number, allowBehind: false, showAllowBehindHint: false, dryRun, cancellationToken);
        }
        catch (MergeException ex)
        {
            Console.Error.WriteLine($"issue-worktree: {ex.Message}");
            return ex.Code;
        }

        CloseResult? close = null;
        if (!dryRun && !keepWorktree)
        {
            var closeService = new CloseService(new GitClient(repoRoot, logger), baseBranch);
            try
            {
                close = await closeService.CloseAsync(
                    number, force: false, discardTemp, keepBranch: false, dryRun: false, cancellationToken);
            }
            catch (CloseException ex)
            {
                Console.Error.WriteLine($"issue-worktree: the task is merged, but the tree is not removed: {ex.Message}");
                return ex.Code;
            }
        }

        DoneMoveResult? doneMove = null;
        if (done)
        {
            try
            {
                doneMove = await DoneMover.MoveAsync(
                    repoRoot,
                    new GitClient(repoRoot, logger),
                    IssueId.Parse(number),
                    cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException or GitException)
            {
                Console.Error.WriteLine(DoneMoveFailure(number, ex));
                return 1;
            }
        }

        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(new AcceptResult(merge, close, doneMove)));
            return 0;
        }

        var lines = new List<string>
        {
            $"branch={merge.Branch}",
            $"base={merge.BaseBranch}",
            $"merge={(merge.AlreadyMerged ? "already" : merge.DryRun ? "dry-run" : "done")}",
        };

        if (merge.MergeCommit.Length > 0)
        {
            lines.Add($"commit={merge.MergeCommit}");
        }

        if (close is not null)
        {
            lines.Add("worktree=removed");
            lines.Add($"branch-deleted={(close.BranchDeleted ? "yes" : "no")}");
            lines.AddRange(close.Warnings.Select(warning => $"warning: {warning}"));
        }
        else if (keepWorktree)
        {
            lines.Add("worktree=kept (--keep-worktree)");
        }
        else if (dryRun)
        {
            lines.Add("worktree=close after merge");
        }

        if (doneMove is not null)
        {
            lines.Add($"done={doneMove.Path}");
        }

        ConsoleOutput.Write(ConsoleOutput.Lines(lines));
        return 0;
    }
}
