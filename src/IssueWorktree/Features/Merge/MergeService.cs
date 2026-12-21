using Issues.Core.Features.Locate;
using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Merge;

/// <summary>The branch cannot be merged into the base: exit code and reason.</summary>
public sealed class MergeException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed record MergeResult(
    string Branch,
    string BaseBranch,
    string TaskPath,
    int Ahead,
    int Behind,
    bool AlreadyMerged,
    bool DryRun,
    string MergeCommit);

/// <summary>
/// `merge`: merges the task branch into the base from the main tree, always `--no-ff` (the base
/// keeps an explicit merge commit). Checks run before merge: the main tree is on the base and clean,
/// the task tree is clean, the branch is not behind the base. A conflict is not resolved for the
/// author: the merge is left as is.
/// </summary>
public sealed class MergeService(GitClient git, string baseBranch)
{
    public async Task<MergeResult> MergeAsync(
        string number,
        bool allowBehind,
        bool showAllowBehindHint,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        IssueId id;
        try
        {
            id = IssueId.Parse(number);
        }
        catch (ArgumentException ex)
        {
            throw new MergeException(1, ex.Message);
        }

        var entries = WorktreeListParser.Parse(
            await git.RunAsync(cancellationToken, "worktree", "list", "--porcelain"));
        if (entries.Count == 0)
        {
            throw new MergeException(4, "git worktree list returned no worktrees");
        }

        var defaultPath = Path.GetFullPath(entries[0].Path);
        var task = FindTask(entries, id.Number);
        if (task is null)
        {
            throw new MergeException(3, $"the worktree of task {id.Number} not found");
        }

        if (task.Branch is null || task.Detached)
        {
            throw new MergeException(2, $"the tree {task.Path} has no branch - nothing to merge");
        }

        var branch = task.Branch;
        var taskPath = Path.GetFullPath(task.Path);
        if (TaskBranchIdentity.Find(id.Number, branch, taskPath) is { } mismatch)
        {
            throw new MergeException(
                2,
                $"the tree of task {id.Number} ({mismatch.Path}) holds the branch {mismatch.Branch} of task {mismatch.Actual}: "
                + $"merge merges only the checked-out branch. Switch the tree to the branch of task {id.Number} "
                + $"or run issue-worktree merge {mismatch.Actual}");
        }

        var defaultGit = new GitClient(defaultPath);

        var currentBase = (await defaultGit.RunAsync(cancellationToken, "branch", "--show-current")).Trim();
        if (!currentBase.Equals(baseBranch, StringComparison.Ordinal))
        {
            throw new MergeException(
                2,
                $"the main tree is on <{currentBase}>, not on <{baseBranch}> - switch it");
        }

        var defaultChanges = GitFacts.Lines(await defaultGit.RunAsync(
            cancellationToken, "status", "--porcelain", "--untracked-files=normal"));
        if (defaultChanges.Count > 0)
        {
            throw new MergeException(
                2,
                "the main tree has uncommitted changes: "
                + string.Join("; ", defaultChanges.Take(10)));
        }

        var mergeInProgress = (await defaultGit.TryRunAsync(
            cancellationToken, "rev-parse", "-q", "--verify", "MERGE_HEAD")).ExitCode == 0;
        if (mergeInProgress)
        {
            throw new MergeException(2, "the main tree has an unfinished merge - finish or abort it");
        }

        var taskGit = new GitClient(taskPath);
        var taskChanges = GitFacts.Lines(await taskGit.RunAsync(
            cancellationToken, "status", "--porcelain", "--untracked-files=normal"));
        if (taskChanges.Count > 0)
        {
            throw new MergeException(
                2,
                "the task tree has uncommitted changes: "
                + string.Join("; ", taskChanges.Take(10)));
        }

        var ahead = await GitFacts.CountAsync(defaultGit, $"{baseBranch}..{branch}", cancellationToken);
        var behind = await GitFacts.CountAsync(defaultGit, $"{branch}..{baseBranch}", cancellationToken);

        if (ahead == 0)
        {
            return new MergeResult(branch, baseBranch, taskPath, 0, behind, true, dryRun, "");
        }

        if (behind > 0 && !allowBehind)
        {
            var hint = showAllowBehindHint ? " or repeat with --allow-behind" : "";
            throw new MergeException(
                2,
                $"the branch is behind {baseBranch} by {behind} - run issue-worktree sync {id.Number}{hint}");
        }

        if (dryRun)
        {
            return new MergeResult(branch, baseBranch, taskPath, ahead, behind, false, true, "");
        }

        // Directory rename detection takes an emptied queue (Review -> Done) for a directory rename
        // and drags the task file into a foreign queue; queues are independent directories.
        var merge = await defaultGit.TryRunAsync(
            cancellationToken, "-c", "merge.directoryRenames=false", "merge", "--no-ff", "--no-edit", branch);
        if (merge.ExitCode != 0)
        {
            var conflicts = GitFacts.Lines(await defaultGit.RunAsync(
                cancellationToken, "diff", "--name-only", "--diff-filter=U"));

            var detail = conflicts.Count > 0
                ? "merge conflict: " + string.Join("; ", conflicts)
                : $"git merge failed with exit code {merge.ExitCode}: {merge.StdErr.Trim()}";

            throw new MergeException(
                2,
                detail + ". Resolve the conflict and commit, or abort the merge in the main tree");
        }

        var ancestor = await defaultGit.TryRunAsync(
            cancellationToken, "merge-base", "--is-ancestor", branch, baseBranch);
        if (ancestor.ExitCode != 0)
        {
            throw new MergeException(4, "after merge the branch is not an ancestor of the base - check the history");
        }

        var commit = (await defaultGit.RunAsync(cancellationToken, "rev-parse", "HEAD")).Trim();
        return new MergeResult(branch, baseBranch, taskPath, ahead, behind, false, false, commit);
    }

    private static GitWorktreeEntry? FindTask(IReadOnlyList<GitWorktreeEntry> entries, int taskNumber)
    {
        for (var index = 1; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (GitFacts.IssueNumber(entry.Branch) == taskNumber)
            {
                return entry;
            }

            var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(entry.Path));
            if (name.Equals(taskNumber.ToString(), StringComparison.Ordinal)
                || name.StartsWith(taskNumber + "-", StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }
}
