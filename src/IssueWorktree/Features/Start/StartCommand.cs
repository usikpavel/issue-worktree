using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;

namespace IssueWorktree.Features.Start;

/// <summary>
/// `start`: prints the path, branch and `root` for Serena. The build is part of the step: a Serena
/// instance is started after it. Exit code 5 - the build failed for reasons other than COM projects.
/// </summary>
public static class StartCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string number,
        string? slug,
        string? branch,
        string? worktreesRoot,
        bool noBuild,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var service = new StartService(new GitClient(repoRoot, logger), baseBranch);

        StartResult result;
        try
        {
            result = await service.StartAsync(number, slug, branch, worktreesRoot, noBuild, cancellationToken);
        }
        catch (StartException ex)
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
                $"root={result.Root}",
                $"issue={result.IssueFile}",
                $"status={(result.Created ? "created" : "reused")}",
                $"language={result.Language}",
                $"build={BuildStatusText.ToText(result.Build.Status)}",
            };

            if (result.BuildCommand is { Length: > 0 })
            {
                lines.Add($"build-command={result.BuildCommand}");
            }

            if (result.Behind is { } behind)
            {
                lines.Add($"behind={behind}");
                if (behind > 0)
                {
                    lines.Add(
                        $"note=the tree is behind {baseBranch}: merge the base - issue-worktree sync {number}");
                }
            }

            lines.AddRange(result.Warnings.Select(warning => $"warning={warning}"));
            lines.Add($"serena=after build, use root=\"{result.Root}\"");
            if (result.SlugAuto)
            {
                lines.Add("slug=auto (from the title; for new tasks pass --slug as 2-3 English words: 189-issue-viewer)");
            }

            lines.AddRange(result.Build.Errors.Select(error => $"  {error}"));
            ConsoleOutput.Write(ConsoleOutput.Lines(lines));
        }

        return result.Build.Status == BuildStatus.Failed ? 5 : 0;
    }
}
