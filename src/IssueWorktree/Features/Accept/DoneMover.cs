using System.Text;
using Issues.Core.Features.Locate;
using IssueWorktree.Common;

namespace IssueWorktree.Features.Accept;

/// <summary>The task file moved to `Done`: the path from the root and the commit message.</summary>
public sealed record DoneMoveResult(string Path, string Commit);

/// <summary>
/// `accept --done`: after the merge the task file lies in the main tree in `Issues/Review`; move
/// it to `Issues/Done` and commit with one message. `Done` belongs to the author - only by an
/// explicit flag.
/// </summary>
public static class DoneMover
{
    const string ReviewPrefix = "Issues/Review/";
    const string DonePrefix = "Issues/Done/";

    /// <summary>
    /// Move attempts while the task file is held open by another process: on Windows renaming a
    /// locked file fails with `Permission denied`, and the handle is usually released in a moment.
    /// </summary>
    const int MoveAttempts = 10;

    /// <summary>Pause between move attempts.</summary>
    static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(100);

    public static async Task<DoneMoveResult> MoveAsync(
        string repoRoot,
        GitClient git,
        IssueId id,
        CancellationToken cancellationToken)
    {
        var found = IssueLocator.Find(repoRoot, id)
            .Where(issue => string.Equals(issue.Queue, "Review", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (found.Count == 0)
        {
            throw new InvalidOperationException($"there is no file of task {id.Normalized} in Issues/Review");
        }

        if (found.Count > 1)
        {
            throw new InvalidOperationException(
                $"there are {found.Count} files of task {id.Normalized} in Issues/Review - resolve it manually");
        }

        var source = found[0].RelativePath.Replace('\\', '/');
        if (!source.StartsWith(ReviewPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"unexpected task file path: {source}");
        }

        var target = DonePrefix + source[ReviewPrefix.Length..];
        var targetDirectory = Path.GetDirectoryName(Path.Combine(repoRoot, target.Replace('/', Path.DirectorySeparatorChar)));
        if (targetDirectory is not null)
        {
            Directory.CreateDirectory(targetDirectory);
        }

        await MoveWithRetryAsync(git, source, target, cancellationToken);

        var message = $"{id.Normalized}: task file -> Done (#{id.Number})";
        var messagePath = Path.Combine(Path.GetTempPath(), $"issue-worktree-done-{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(messagePath, message, new UTF8Encoding(false), cancellationToken);
            await git.RunAsync(cancellationToken, "commit", "-q", "-F", messagePath, "--", source, target);
        }
        finally
        {
            try
            {
                File.Delete(messagePath);
            }
            catch (IOException)
            {
                // Temporary message file: not deleted - not a reason to fail the operation.
            }
        }

        CleanupEmptyFolders(repoRoot);
        return new DoneMoveResult(target, message);
    }

    /// <summary>After the move the task folder may be empty: remove empty task folders of the tree.</summary>
    static void CleanupEmptyFolders(string repoRoot)
    {
        var result = IssueFolderCleanup.RemoveEmpty(Path.Combine(repoRoot, "Issues"));
        foreach (var warning in result.Warnings)
        {
            Console.Error.WriteLine($"issue-worktree: cleanup: {warning}");
        }
    }

    /// <summary>
    /// Moves the file in git; a short lock (an editor, an indexer or another reader on Windows)
    /// is retried instead of failing the already merged and closed task.
    /// </summary>
    static async Task MoveWithRetryAsync(
        GitClient git,
        string source,
        string target,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await git.RunAsync(cancellationToken, "mv", "--", source, target);
                return;
            }
            catch (GitException exception) when (IsFileBusy(exception.Message))
            {
                if (attempt >= MoveAttempts)
                {
                    throw new GitException(
                        $"{MoveAttempts} attempts to move the task file to Done were not enough - {exception.Message}");
                }

                await Task.Delay(MoveRetryDelay, cancellationToken);
            }
        }
    }

    static bool IsFileBusy(string message) =>
        message.Contains("Permission denied", StringComparison.OrdinalIgnoreCase)
        || message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase)
        || message.Contains("Device or resource busy", StringComparison.OrdinalIgnoreCase);
}
