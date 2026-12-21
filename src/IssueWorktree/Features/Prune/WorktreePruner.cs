using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Prune;

/// <summary>
/// Cleanup of dead entries: a worktree was removed by hand, and `git worktree list` still shows it.
/// `git worktree prune` removes only the registrations; directories and branches are untouched.
/// </summary>
public sealed class WorktreePruner(GitClient git, string baseBranch)
{
    public async Task<IReadOnlyList<WorktreeEntry>> FindMissingAsync(
        string? worktreesRoot,
        CancellationToken cancellationToken)
    {
        var snapshot = await new WorktreeScanner(git, baseBranch).ReadAsync(
            worktreesRoot, includeSerena: false, cancellationToken);

        return snapshot.Worktrees
            .Where(worktree => !worktree.IsDefault && worktree.Missing)
            .ToList();
    }

    public async Task PruneAsync(bool dryRun, CancellationToken cancellationToken)
    {
        if (dryRun)
        {
            return;
        }

        await git.RunAsync(cancellationToken, "worktree", "prune", "--verbose");
    }
}
