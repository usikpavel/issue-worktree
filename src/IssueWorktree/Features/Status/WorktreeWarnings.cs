using IssueWorktree.Common;

namespace IssueWorktree.Features.Status;

/// <summary>
/// Warnings of `status`: a task tree holds the branch of another task, and `issue/*` branches that
/// are neither merged into the base nor checked out in any worktree. The first means `merge`,
/// `close` and `sync` with the number will refuse; the second is work left only in refs and
/// invisible in the worktree report after `close`.
/// </summary>
public static class WorktreeWarnings
{
    const long TempWarningBytes = 100L * 1024 * 1024;
    public static async Task<IReadOnlyList<string>> CollectAsync(
        GitClient git,
        string baseBranch,
        IReadOnlyList<WorktreeEntry> worktrees,
        CancellationToken cancellationToken)
    {
        var warnings = new List<string>();

        foreach (var worktree in worktrees)
        {
            if (worktree.IsDefault || worktree.Detached || worktree.Branch is null)
            {
                continue;
            }

            var directoryNumber = TaskBranchIdentity.DirectoryNumber(worktree.Path);
            var branchNumber = GitFacts.IssueNumber(worktree.Branch);
            if (directoryNumber is null || branchNumber is null || directoryNumber == branchNumber)
            {
                continue;
            }

            warnings.Add(
                $"the tree of task {directoryNumber} ({worktree.Path}) holds the branch {worktree.Branch} "
                + $"of task {branchNumber}: merge/close/sync with number {directoryNumber} will refuse");
        }

        foreach (var worktree in worktrees.Where(entry => !entry.IsDefault))
        {
            if (worktree.IssueNumber is not { } number)
            {
                continue;
            }

            if (worktree.Behind is > 0)
            {
                warnings.Add(
                    $"the tree of task {number} is behind {baseBranch} by {worktree.Behind} commit(s) - "
                    + $"merge the base: issue-worktree sync {number}");
            }

            if (worktree.TempBytes > TempWarningBytes)
            {
                warnings.Add(
                    $"Temp of tree {number} is {worktree.TempBytes / (1024 * 1024)} MB: clean it up - "
                    + $"issue-worktree clean-temp {number}");
            }
        }

        var checkedOut = worktrees
            .Where(worktree => worktree.Branch is not null)
            .Select(worktree => worktree.Branch!)
            .ToHashSet(StringComparer.Ordinal);

        var unmerged = GitFacts.Lines(await git.RunAsync(
            cancellationToken,
            "branch",
            "--list",
            "issue/*",
            "--no-merged",
            baseBranch,
            "--format=%(refname:short)"));

        foreach (var branch in unmerged)
        {
            if (checkedOut.Contains(branch))
            {
                continue;
            }

            warnings.Add(
                $"the branch {branch} is not merged into {baseBranch} and is not checked out in any tree - "
                + "the work is outside the base: bring it back with issue-worktree start <number> or merge it by hand");
        }

        return warnings;
    }
}
