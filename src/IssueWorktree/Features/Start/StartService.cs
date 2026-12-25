using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Issues.Core.Features.Locate;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Start;

/// <summary>The task cannot be started: exit code and a clear reason.</summary>
public sealed class StartException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed record StartResult(
    int Id,
    string Path,
    string Branch,
    string Root,
    bool Created,
    bool Reused,
    string IssueFile,
    bool SlugAuto,
    string Language,
    string? BuildCommand,
    BuildReport Build,
    IReadOnlyList<string> Warnings,
    int? Behind);

/// <summary>
/// `start`: a task workspace in one step - a branch from the base, a worktree in the shared root,
/// the task file moved to `In Progress` with a commit, and the build. A repeated run reuses the
/// worktree and only brings the task file to the required state.
/// </summary>
public sealed class StartService(GitClient git, string baseBranch)
{
    private static readonly HashSet<string> AllowedQueues = new(StringComparer.OrdinalIgnoreCase)
    {
        "Backlog", "Immediately", "Delayed", "In Progress",
    };

    private static readonly Regex IssueInBranch = new(@"^issue/(\d+)(?:-|$)", RegexOptions.Compiled);

    /// <summary>Commit attempts while `index.lock` is busy: another `git status` holds it for milliseconds.</summary>
    const int CommitAttempts = 10;

    /// <summary>Pause between commit attempts.</summary>
    static readonly TimeSpan CommitRetryDelay = TimeSpan.FromMilliseconds(100);

    public async Task<StartResult> StartAsync(
        string number,
        string? slugOverride,
        string? branchOverride,
        string? worktreesRoot,
        bool noBuild,
        CancellationToken cancellationToken)
    {
        IssueId id;
        try
        {
            id = IssueId.Parse(number);
        }
        catch (ArgumentException ex)
        {
            throw new StartException(1, ex.Message);
        }

        var porcelain = await git.RunAsync(cancellationToken, "worktree", "list", "--porcelain");
        var entries = WorktreeListParser.Parse(porcelain);
        if (entries.Count == 0)
        {
            throw new StartException(4, "git worktree list returned no worktrees");
        }

        var defaultPath = Path.GetFullPath(entries[0].Path);
        var worktreesDirectory = string.IsNullOrWhiteSpace(worktreesRoot)
            ? WorktreeSettings.DefaultWorktreesRoot(defaultPath)
            : Path.GetFullPath(worktreesRoot);
        Directory.CreateDirectory(worktreesDirectory);

        var taskNumber = id.Parts[0];
        var existing = FindExisting(entries, taskNumber, branchOverride);
        if (id.Parts.Count > 1 && existing is null)
        {
            throw new StartException(
                2,
                $"create the parent task tree first: issue-worktree start {taskNumber}");
        }

        var issueRoot = existing is null ? defaultPath : Path.GetFullPath(existing.Path);
        var issue = TryFindIssue(issueRoot, id);
        if (issue is null && existing is not null && TryFindIssue(defaultPath, id) is not null)
        {
            // The tree may be behind the base: the task file is in the main tree, but not in the task tree.
            throw new StartException(
                2,
                $"the tree {existing.Path} is behind {baseBranch}: the task file is not in it; "
                + $"merge the base - issue-worktree sync {id.Normalized}");
        }

        if (issue is null)
            throw new StartException(3, $"task {id.Normalized} not found");

        // Check before creating the worktree: otherwise a failed `start` leaves a branch and a tree
        // on the old state of the base, and a repeated run reuses them.
        if (existing is null)
            await EnsureIssueInBaseAsync(issue.RelativePath, cancellationToken);

        // Detect the language before the worktree is created: a refusal must not leave a branch
        // and a tree behind. A new worktree is a copy of the base, so the main tree is the source.
        var languageSource = existing is null ? defaultPath : Path.GetFullPath(existing.Path);
        var basePlan = LanguageDetector.Detect(languageSource);

        string path;
        string branch;
        var created = false;

        if (existing is not null)
        {
            path = Path.GetFullPath(existing.Path);
            branch = existing.Branch
                ?? throw new StartException(2, $"the tree {path} has no branch - remove it and create again");
        }
        else
        {
            var slug = slugOverride is { Length: > 0 } ? slugOverride : TitleSlug.FromIssue(issue);
            branch = branchOverride is { Length: > 0 } ? branchOverride : $"issue/{taskNumber}-{slug}";
            path = Path.Combine(worktreesDirectory, $"{taskNumber}-{slug}");
            if (Directory.Exists(path))
            {
                throw new StartException(
                    2,
                    $"the directory {path} already exists, but is not registered as a worktree");
            }

            var branchExists = (await git.RunAsync(cancellationToken, "branch", "--list", branch))
                .Trim().Length > 0;

            if (branchExists)
            {
                await git.RunAsync(cancellationToken, "worktree", "add", path, branch);
            }
            else
            {
                await git.RunAsync(cancellationToken, "worktree", "add", "-b", branch, path, baseBranch);
            }

            created = true;
        }

        var behind = existing is null ? null : await CountBehindAsync(path, cancellationToken);
        var issueFile = await MoveIssueAsync(path, issue, id, cancellationToken);
        var plan = basePlan.Rebase(path);
        var build = await new TreeBuilder().BuildAsync(plan, noBuild, cancellationToken);
        var warnings = TreeBuilder.Warnings(build);

        var slugAuto = created && slugOverride is not { Length: > 0 };
        return new StartResult(
            taskNumber, path, branch, path, created, !created, issueFile, slugAuto,
            plan.Language, plan.BuildCommand, build, warnings, behind);
    }

    private static GitWorktreeEntry? FindExisting(
        IReadOnlyList<GitWorktreeEntry> entries,
        int taskNumber,
        string? branchOverride)
    {
        foreach (var entry in entries.Skip(1))
        {
            if (branchOverride is { Length: > 0 }
                && string.Equals(entry.Branch, branchOverride, StringComparison.Ordinal))
            {
                return entry;
            }

            if (entry.Branch is not null)
            {
                var match = IssueInBranch.Match(entry.Branch);
                if (match.Success
                    && int.TryParse(match.Groups[1].Value, out var number)
                    && number == taskNumber)
                {
                    return entry;
                }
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

    private static LocatedIssue? TryFindIssue(string repoRoot, IssueId id)
    {
        IReadOnlyList<LocatedIssue> found;
        try
        {
            found = IssueLocator.Find(repoRoot, id);
        }
        catch (InvalidOperationException ex)
        {
            throw new StartException(1, ex.Message);
        }

        if (found.Count == 0)
            return null;

        if (found.Count > 1)
        {
            throw new StartException(
                2,
                $"number {id.Normalized} found in several queues: "
                + string.Join(", ", found.Select(item => item.RelativePath)));
        }

        var issue = found[0];
        if (!AllowedQueues.Contains(issue.Queue))
        {
            throw new StartException(
                2,
                $"task {id.Normalized} is in queue <{issue.Queue}> - cannot start work on it");
        }

        return issue;
    }

    /// <summary>
    /// The task file must be in the base branch **before** the worktree is created: otherwise
    /// `worktree add` succeeds, moving the file fails, and a tree on the old base remains.
    /// </summary>
    async Task EnsureIssueInBaseAsync(string relativePath, CancellationToken cancellationToken)
    {
        var result = await git.TryRunAsync(cancellationToken, "cat-file", "-e", $"{baseBranch}:{relativePath}");
        if (result.ExitCode != 0)
            throw new StartException(2, $"the task file is not committed to branch {baseBranch}: {relativePath}");
    }

    /// <summary>How far the tree is behind the base (`HEAD..base`) - for the `sync` hint in the `start` output.</summary>
    async Task<int?> CountBehindAsync(string worktreePath, CancellationToken cancellationToken)
    {
        var count = (await new GitClient(worktreePath).RunAsync(
            cancellationToken, "rev-list", "--count", $"HEAD..{baseBranch}")).Trim();
        return int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var behind) ? behind : null;
    }

    private async Task<string> MoveIssueAsync(
        string worktreePath,
        LocatedIssue issue,
        IssueId id,
        CancellationToken cancellationToken)
    {
        // Issues/<queue>/<tail> -> Issues/In Progress/<tail>
        var parts = issue.RelativePath.Split('/');
        if (parts.Length < 3 || !parts[0].Equals("Issues", StringComparison.Ordinal))
        {
            throw new StartException(2, $"unexpected task file path: {issue.RelativePath}");
        }

        var rest = string.Join('/', parts.Skip(2));
        var targetRelative = $"Issues/In Progress/{rest}";
        var sourceFull = Path.Combine(worktreePath, issue.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var targetFull = Path.Combine(worktreePath, targetRelative.Replace('/', Path.DirectorySeparatorChar));

        if (issue.Queue.Equals("In Progress", StringComparison.OrdinalIgnoreCase))
        {
            // A repeated `start` after an `index.lock` failure: the file is already in `In Progress`,
            // but the move may still be staged - bring it to a commit.
            await CommitStagedMoveAsync(
                new GitClient(worktreePath), worktreePath, targetRelative, CommitMessage(id), cancellationToken);
            CleanupEmptyFolders(worktreePath);
            return targetRelative;
        }

        if (!File.Exists(sourceFull))
        {
            if (File.Exists(targetFull))
            {
                await CommitStagedMoveAsync(
                    new GitClient(worktreePath), worktreePath, targetRelative, CommitMessage(id), cancellationToken);
                CleanupEmptyFolders(worktreePath);
                return targetRelative;
            }

            throw new StartException(
                2,
                $"the task file is not committed to branch {baseBranch}: {issue.RelativePath}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetFull)!);

        string sourceText;
        bool hasBom;
        try
        {
            (sourceText, hasBom) = Utf8TextFile.Read(sourceFull);
        }
        catch (TextEncodingException ex)
        {
            throw new StartException(2, ex.Message);
        }

        var rewritten = RelativeLinks.Rewrite(
            sourceText, Path.GetDirectoryName(sourceFull)!, Path.GetDirectoryName(targetFull)!);
        foreach (var target in rewritten.BrokenTargets)
            Console.Error.WriteLine($"start: link <{target}> was broken before the move - left as is");
        if (!string.Equals(rewritten.Text, sourceText, StringComparison.Ordinal))
            Utf8TextFile.Write(sourceFull, rewritten.Text, hasBom);

        var worktreeGit = new GitClient(worktreePath);
        await worktreeGit.RunAsync(cancellationToken, "mv", issue.RelativePath, targetRelative);

        var staged = (await worktreeGit.RunAsync(cancellationToken, "diff", "--cached", "--name-only"))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var allowed = new[] { issue.RelativePath, targetRelative };
        if (staged.Any(path => !allowed.Contains(path, StringComparer.Ordinal)))
        {
            throw new StartException(
                2,
                "there are unrelated changes in the index - the task file is moved, but not committed");
        }

        var message = CommitMessage(id);

        await CommitAsync(worktreeGit, worktreePath, message, cancellationToken);
        CleanupEmptyFolders(worktreePath);
        return targetRelative;
    }

    /// <summary>After the move the task folder may be empty: remove empty task folders of the tree.</summary>
    static void CleanupEmptyFolders(string treePath)
    {
        var result = IssueFolderCleanup.RemoveEmpty(Path.Combine(treePath, "Issues"));
        foreach (var warning in result.Warnings)
        {
            Console.Error.WriteLine($"start: cleanup: {warning}");
        }
    }

    /// <summary>
    /// The task file move is already staged (a repeated `start` after an `index.lock` failure):
    /// commit it if the index has nothing else. An empty index is not an error: the file is already
    /// in `In Progress` and committed.
    /// </summary>
    static async Task CommitStagedMoveAsync(
        GitClient worktreeGit,
        string worktreePath,
        string targetRelative,
        string message,
        CancellationToken cancellationToken)
    {
        var staged = (await worktreeGit.RunAsync(cancellationToken, "diff", "--cached", "--name-only"))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (staged.Count == 0)
            return;

        var fileName = targetRelative[(targetRelative.LastIndexOf('/') + 1)..];
        var allowed = staged.All(path =>
            path.Equals(targetRelative, StringComparison.Ordinal)
            || (path.StartsWith("Issues/", StringComparison.Ordinal)
                && path.EndsWith("/" + fileName, StringComparison.Ordinal)));
        if (!allowed)
            throw new StartException(2, "there are unrelated changes in the index - the task file move is not committed");

        await CommitAsync(worktreeGit, worktreePath, message, cancellationToken);
    }

    static bool IsIndexLock(string message) =>
        message.Contains("index.lock", StringComparison.Ordinal);

    static string CommitMessage(IssueId id) =>
        id.Parts.Count > 1
            ? $"{id.Normalized}: subtask taken into work (#{id.Parts[0]})"
            : $"{id.Normalized}: task taken into work (#{id.Parts[0]})";

    /// <summary>
    /// Commits the task file move. `index.lock` in the tree is held by other processes too (an
    /// editor, another agent): 10 attempts of 100 ms survive the race, and after that a clear error
    /// replaces exit code 128 from git.
    /// </summary>
    internal static async Task CommitAsync(
        GitClient worktreeGit,
        string worktreePath,
        string message,
        CancellationToken cancellationToken)
    {
        var messageFile = Path.Combine(worktreePath, "Temp", "issue-worktree-start-commit.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(messageFile)!);

        await File.WriteAllTextAsync(
            messageFile, message + Environment.NewLine, new UTF8Encoding(false), cancellationToken);
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await worktreeGit.RunAsync(cancellationToken, "commit", "-F", messageFile);
                    return;
                }
                catch (GitException exception) when (IsIndexLock(exception.Message))
                {
                    if (attempt >= CommitAttempts)
                        throw new StartException(
                            2,
                            $"index.lock is held by another process: {CommitAttempts} attempts were not enough - {exception.Message}");

                    await Task.Delay(CommitRetryDelay, cancellationToken);
                }
            }
        }
        finally
        {
            File.Delete(messageFile);
        }
    }
}
