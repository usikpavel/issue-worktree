using System.Globalization;
using Issues.Core.Features.Locate;
using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Close;

/// <summary>The tree cannot be removed: exit code and reason.</summary>
public sealed class CloseException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed record CloseResult(
    string Path,
    string Branch,
    bool DryRun,
    bool Merged,
    bool Forced,
    bool SerenaStopped,
    bool BranchDeleted,
    IReadOnlyList<string> DiscardedTemp,
    IReadOnlyList<string> Actions,
    IReadOnlyList<string> Warnings);

/// <summary>
/// `close`: stops the Serena instance of the root (before removing the directory - by the live root
/// path), removes the worktree and deletes the merged branch. An unmerged branch and uncommitted
/// changes are not removed without `--force`; `Temp/` is not moved anywhere - the files are shown
/// and removed only with an explicit `--discard-temp`.
/// </summary>
public sealed class CloseService(GitClient git, string baseBranch, SerenaClient? serena = null)
{
    private readonly SerenaClient _serena = serena ?? SerenaClient.Default();

    public async Task<CloseResult> CloseAsync(
        string number,
        bool force,
        bool discardTemp,
        bool keepBranch,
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
            throw new CloseException(1, ex.Message);
        }

        var entries = WorktreeListParser.Parse(
            await git.RunAsync(cancellationToken, "worktree", "list", "--porcelain"));
        if (entries.Count == 0)
        {
            throw new CloseException(4, "git worktree list returned no worktrees");
        }

        var defaultPath = Path.GetFullPath(entries[0].Path);
        var task = WorktreeLookup.FindTask(entries, id.Number);
        if (task is null)
        {
            throw new CloseException(3, $"the worktree of task {id.Number} not found");
        }

        if (task.Branch is null || task.Detached)
        {
            throw new CloseException(2, $"the tree {task.Path} has no branch - remove it by hand");
        }

        var path = Path.GetFullPath(task.Path);
        var branch = task.Branch;
        if (TaskBranchIdentity.Find(id.Number, branch, path) is { } mismatch)
        {
            throw new CloseException(
                2,
                $"the tree of task {id.Number} ({mismatch.Path}) holds the branch {mismatch.Branch} of task {mismatch.Actual}: "
                + $"close would remove the tree and delete only this branch. Switch the tree to the branch of task {id.Number}, "
                + $"and close the tree of task {mismatch.Actual} separately");
        }

        var worktreeGit = new GitClient(path);

        var merged = (await worktreeGit.TryRunAsync(
            cancellationToken, "merge-base", "--is-ancestor", branch, baseBranch)).ExitCode == 0;

        if (!merged && !force)
        {
            var lost = GitFacts.Lines(await worktreeGit.RunAsync(
                cancellationToken, "log", "--oneline", $"{baseBranch}..{branch}"));

            throw new CloseException(
                2,
                $"the branch is not merged into {baseBranch}: {string.Join("; ", lost.Take(10))}. "
                + "To remove it anyway, repeat with --force");
        }

        var changes = GitFacts.Lines(await worktreeGit.RunAsync(
            cancellationToken, "status", "--porcelain", "--untracked-files=normal"));
        if (changes.Count > 0 && !force)
        {
            throw new CloseException(
                2,
                "the tree has uncommitted changes: "
                + string.Join("; ", changes.Take(10))
                + ". To remove it anyway, repeat with --force");
        }

        var temp = GitFacts.Lines(await worktreeGit.RunAsync(
            cancellationToken, "ls-files", "--others", "--ignored", "--exclude-standard", "--", "Temp"));
        if (temp.Count > 0 && !discardTemp)
        {
            throw new CloseException(
                2,
                $"there are files in Temp/: {string.Join("; ", temp.Take(10))}"
                + (temp.Count > 10 ? $"; and {temp.Count - 10} more" : "")
                + ". Save what you need or repeat with --discard-temp");
        }

        var ignored = GitFacts.Lines(await worktreeGit.RunAsync(
                cancellationToken, "status", "--porcelain", "--ignored=matching", "--untracked-files=normal"))
            .Count(line => line.StartsWith("!!", StringComparison.Ordinal));

        var actions = new List<string>
        {
            $"stop Serena for {path}",
            "git worktree remove" + (force ? " --force" : "") + $" {path}",
        };
        if (!keepBranch)
        {
            actions.Add($"git branch {(merged ? "-d" : "-D")} {branch}");
        }

        actions.Add("git worktree prune");

        var warnings = new List<string>();
        if (ignored > 0)
        {
            warnings.Add($"ignored artifacts: {ignored} (bin/obj and similar do not block removal)");
        }

        if (dryRun)
        {
            return new CloseResult(
                path, branch, true, merged, force, false, false,
                discardTemp ? temp : [], actions, warnings);
        }

        var (stopped, serenaWarning, serenaError) = await StopSerenaAsync(path, cancellationToken);
        if (serenaError is not null)
        {
            throw new CloseException(6, serenaError);
        }

        if (serenaWarning is not null)
        {
            warnings.Add(serenaWarning);
        }

        try
        {
            if (force)
            {
                await git.RunAsync(cancellationToken, "worktree", "remove", "--force", path);
            }
            else
            {
                await git.RunAsync(cancellationToken, "worktree", "remove", path);
            }
        }
        catch (GitException ex)
        {
            throw new CloseException(
                4,
                $"could not remove the worktree: {ex.Message}. "
                + "Close Visual Studio and terminals in this directory and repeat");
        }

        await git.RunAsync(cancellationToken, "worktree", "prune", "--verbose");

        var branchDeleted = false;
        if (!keepBranch)
        {
            await git.RunAsync(cancellationToken, "branch", merged ? "-d" : "-D", branch);
            branchDeleted = true;
        }

        try
        {
            var taskId = new IssueId(id.Number, [id.Number]);
            var issue = IssueLocator.Find(defaultPath, taskId)
                .FirstOrDefault(item => item.Id == id.Number.ToString(CultureInfo.InvariantCulture));

            if (issue is { Queue: "In Progress" })
            {
                warnings.Add($"the task file {id.Number} is still in In Progress - the work was merged out of order");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            // The task file is a hint, not a precondition: closing is not blocked.
        }

        return new CloseResult(
            path, branch, false, merged, force, stopped, branchDeleted,
            discardTemp ? temp : [], actions, warnings);
    }

    private async Task<(bool Stopped, string? Warning, string? Error)> StopSerenaAsync(
        string worktreePath,
        CancellationToken cancellationToken)
    {
        var client = _serena;

        var stop = await client.RunAsync(["stop", worktreePath], cancellationToken);
        if (!stop.Available)
        {
            return (false, $"Serena instance not checked: {stop.Error}", null);
        }

        if (stop.ExitCode != 0)
        {
            return (false, null,
                $"serena-mcp-proxy stop exited with code {stop.ExitCode}: {stop.StdErr.Trim()}");
        }

        var status = await client.ReadAsync(cancellationToken);
        if (!status.Available)
        {
            return (true, $"Serena stopped, could not verify: {status.Error}", null);
        }

        if (status.Instances.Any(instance => GitFacts.SamePath(instance.Root, worktreePath)))
        {
            return (false, null, $"the Serena instance for {worktreePath} is still alive - close it and repeat");
        }

        return (true, null, null);
    }
}
