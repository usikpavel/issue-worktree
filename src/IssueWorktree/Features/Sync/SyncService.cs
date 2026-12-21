using System.Globalization;
using System.Text.RegularExpressions;
using Issues.Core.Features.Locate;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Sync;

/// <summary>The base cannot be merged into the tree: exit code and reason.</summary>
public sealed class SyncException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed record SyncResult(
    string Path,
    string Branch,
    string BaseBranch,
    bool AlreadyUpToDate,
    bool Merged,
    bool Aborted,
    int Ahead,
    int Behind,
    string Language,
    string? BuildCommand,
    BuildReport Build,
    IReadOnlyList<string> Warnings);

/// <summary>
/// `sync`: merges the base into the task tree branch with a regular merge (not rebase) and builds
/// the tree. A dirty tree and an unfinished merge are not forced: the work stays as is until decided.
/// </summary>
public sealed class SyncService(GitClient git, string baseBranch)
{
    private static readonly Regex IssueInBranch = new(@"^issue/(\d+)(?:-|$)", RegexOptions.Compiled);

    public async Task<SyncResult> SyncAsync(
        string? number,
        string? path,
        bool abort,
        bool noBuild,
        CancellationToken cancellationToken)
    {
        var porcelain = await git.RunAsync(cancellationToken, "worktree", "list", "--porcelain");
        var entries = WorktreeListParser.Parse(porcelain);
        if (entries.Count == 0)
        {
            throw new SyncException(4, "git worktree list returned no worktrees");
        }

        var target = await ResolveAsync(entries, number, path, cancellationToken);
        if (target.IsDefault)
        {
            throw new SyncException(2, "this is the main worktree - sync is for a task worktree");
        }

        if (target.Entry.Detached || target.Entry.Branch is null)
        {
            throw new SyncException(2, "the branch is detached - sync is not possible");
        }

        var worktreePath = Path.GetFullPath(target.Entry.Path);
        var branch = target.Entry.Branch;
        var worktreeGit = new GitClient(worktreePath);
        var inMerge = (await worktreeGit.TryRunAsync(
            cancellationToken, "rev-parse", "-q", "--verify", "MERGE_HEAD")).ExitCode == 0;

        if (abort)
        {
            if (!inMerge)
            {
                return new SyncResult(
                    worktreePath, branch, baseBranch,
                    AlreadyUpToDate: true, Merged: false, Aborted: false,
                    Ahead: 0, Behind: 0,
                    LanguageDetector.Unknown, null,
                    new BuildReport(BuildStatus.Skipped, -1, []), []);
            }

            await worktreeGit.RunAsync(cancellationToken, "merge", "--abort");
            return new SyncResult(
                worktreePath, branch, baseBranch,
                AlreadyUpToDate: false, Merged: false, Aborted: true,
                Ahead: 0, Behind: 0,
                LanguageDetector.Unknown, null,
                new BuildReport(BuildStatus.Skipped, -1, []), []);
        }

        if (number is { Length: > 0 }
            && TaskBranchIdentity.Find(IssueId.Parse(number).Number, branch, worktreePath) is { } mismatch)
        {
            throw new SyncException(
                2,
                $"the tree of task {mismatch.Requested} ({mismatch.Path}) holds the branch {mismatch.Branch} "
                + $"of task {mismatch.Actual}: sync synchronizes the checked-out branch. "
                + $"Run sync {mismatch.Actual} or sync without a number from the tree directory");
        }

        if (inMerge)
        {
            throw new SyncException(
                2,
                "an unfinished merge - resolve the conflict and commit, or run sync --abort");
        }

        var changes = Lines(await worktreeGit.RunAsync(
            cancellationToken, "status", "--porcelain", "--untracked-files=normal"));
        if (changes.Count > 0)
        {
            throw new SyncException(
                2,
                "the tree has uncommitted changes: "
                + string.Join("; ", changes.Take(10))
                + (changes.Count > 10 ? $"; and {changes.Count - 10} more" : ""));
        }

        var behind = await CountAsync(worktreeGit, $"HEAD..{baseBranch}", cancellationToken);
        var ahead = await CountAsync(worktreeGit, $"{baseBranch}..HEAD", cancellationToken);

        if (behind == 0)
        {
            return new SyncResult(
                worktreePath, branch, baseBranch,
                AlreadyUpToDate: true, Merged: false, Aborted: false,
                ahead, 0,
                LanguageDetector.Unknown, null,
                new BuildReport(BuildStatus.Skipped, -1, []), []);
        }

        // Directory rename detection takes an emptied queue (Review -> Done) for a directory rename
        // and drags the task file into a foreign queue; queues are independent directories.
        var merge = await worktreeGit.TryRunAsync(
            cancellationToken, "-c", "merge.directoryRenames=false", "merge", baseBranch, "--no-edit");
        if (merge.ExitCode != 0)
        {
            var conflicts = Lines(await worktreeGit.RunAsync(
                cancellationToken, "diff", "--name-only", "--diff-filter=U"));

            var detail = conflicts.Count > 0
                ? "merge conflict: " + string.Join("; ", conflicts)
                : $"merge failed with exit code {merge.ExitCode}: {merge.StdErr.Trim()}";

            throw new SyncException(
                2,
                detail + ". Resolve the conflict and commit, or run sync --abort");
        }

        ahead = await CountAsync(worktreeGit, $"{baseBranch}..HEAD", cancellationToken);
        behind = await CountAsync(worktreeGit, $"HEAD..{baseBranch}", cancellationToken);

        var plan = LanguageDetector.Detect(worktreePath);
        var build = await new TreeBuilder().BuildAsync(plan, noBuild, cancellationToken);

        return new SyncResult(
            worktreePath, branch, baseBranch,
            AlreadyUpToDate: false, Merged: true, Aborted: false,
            ahead, behind,
            plan.Language, plan.BuildCommand, build, TreeBuilder.Warnings(build));
    }

    private sealed record Resolved(GitWorktreeEntry Entry, bool IsDefault);

    private async Task<Resolved> ResolveAsync(
        IReadOnlyList<GitWorktreeEntry> entries,
        string? number,
        string? path,
        CancellationToken cancellationToken)
    {
        var defaultPath = Path.GetFullPath(entries[0].Path);

        if (path is { Length: > 0 })
        {
            var full = Path.GetFullPath(path);
            var match = entries.FirstOrDefault(entry => SamePath(entry.Path, full));
            if (match is null)
            {
                throw new SyncException(3, $"worktree not found: {full}");
            }

            return new Resolved(match, SamePath(match.Path, defaultPath));
        }

        if (number is { Length: > 0 })
        {
            int id;
            try
            {
                id = IssueId.Parse(number).Number;
            }
            catch (ArgumentException ex)
            {
                throw new SyncException(1, ex.Message);
            }

            for (var index = 1; index < entries.Count; index++)
            {
                var entry = entries[index];
                if (entry.Branch is not null && IssueNumber(entry.Branch) == id)
                {
                    return new Resolved(entry, false);
                }

                var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(entry.Path));
                if (name.Equals(id.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                    || name.StartsWith(id.ToString(CultureInfo.InvariantCulture) + "-", StringComparison.Ordinal))
                {
                    return new Resolved(entry, false);
                }
            }

            throw new SyncException(3, $"worktree of task {id} not found");
        }

        var currentDirectory = Directory.GetCurrentDirectory();
        var top = await new GitClient(currentDirectory)
            .TryRunAsync(cancellationToken, "rev-parse", "--show-toplevel");
        if (top.ExitCode != 0)
        {
            throw new SyncException(
                3,
                "the current directory is not in a git repository; pass a task number or --path");
        }

        var currentPath = Path.GetFullPath(top.StdOut.Trim());
        var current = entries.FirstOrDefault(entry => SamePath(entry.Path, currentPath));
        if (current is null)
        {
            throw new SyncException(3, $"the current directory is not a git worktree: {currentPath}");
        }

        return new Resolved(current, SamePath(current.Path, defaultPath));
    }

    private static async Task<int> CountAsync(
        GitClient client,
        string range,
        CancellationToken cancellationToken)
    {
        var text = (await client.RunAsync(cancellationToken, "rev-list", "--count", range)).Trim();
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : 0;
    }

    private static List<string> Lines(string text)
        => text.Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .ToList();

    private static int? IssueNumber(string branch)
    {
        var match = IssueInBranch.Match(branch);
        return match.Success
               && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static bool SamePath(string left, string right)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(left))
            .Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
}
