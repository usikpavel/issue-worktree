using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;

namespace IssueWorktree.Features.Sync;

/// <summary>
/// `sync`: exit code 2 - the tree is dirty, a merge is unfinished or has conflicts; exit code 5 -
/// the build failed for reasons other than COM projects.
/// </summary>
public static class SyncCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string? number,
        string? path,
        bool abort,
        bool noBuild,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var service = new SyncService(new GitClient(repoRoot, logger), baseBranch);

        SyncResult result;
        try
        {
            result = await service.SyncAsync(number, path, abort, noBuild, cancellationToken);
        }
        catch (SyncException ex)
        {
            Console.Error.WriteLine($"issue-worktree: {ex.Message}");
            return ex.Code;
        }
        catch (LanguageException ex)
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
                $"path={result.Path}",
                $"branch={result.Branch}",
                $"base={result.BaseBranch}",
                $"ahead={result.Ahead} behind={result.Behind}",
                $"merge={(result.Aborted ? "aborted" : result.Merged ? "merged" : "already-up-to-date")}",
                $"language={result.Language}",
                $"build={BuildStatusText.ToText(result.Build.Status)}",
            };

            if (result.BuildCommand is { Length: > 0 })
            {
                lines.Add($"build-command={result.BuildCommand}");
            }

            lines.AddRange(result.Warnings.Select(warning => $"warning={warning}"));
            lines.AddRange(result.Build.Errors.Select(error => $"  {error}"));
            ConsoleOutput.Write(ConsoleOutput.Lines(lines));
        }

        return result.Build.Status == BuildStatus.Failed ? 5 : 0;
    }
}
