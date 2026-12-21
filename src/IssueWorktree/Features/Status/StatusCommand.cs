using Issues.Core.Features.Locate;
using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;

namespace IssueWorktree.Features.Status;

/// <summary>
/// `status`: inventory of worktrees and Serena instances. Changes nothing; states and close
/// candidates are printed for a decision.
/// </summary>
public static class StatusCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string? worktreesRoot,
        string? number,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        IssueId? issue;
        try
        {
            issue = string.IsNullOrWhiteSpace(number) ? null : IssueId.Parse(number);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"issue-worktree: {ex.Message}");
            return 1;
        }

        var git = new GitClient(repoRoot, logger);
        var scanner = new WorktreeScanner(git, baseBranch);
        var snapshot = await scanner.ReadAsync(worktreesRoot, includeSerena: true, cancellationToken);
        var warnings = await WorktreeWarnings.CollectAsync(git, baseBranch, snapshot.Worktrees, cancellationToken);

        var orphans = snapshot.SerenaInstances
            .Where(instance => !Directory.Exists(instance.Root))
            .ToList();

        var report = new WorktreeStatusReport(
            snapshot.RepoRoot,
            snapshot.BaseBranch,
            snapshot.WorktreesRoot,
            snapshot.DefaultPath,
            snapshot.Worktrees,
            snapshot.SerenaInstances,
            orphans,
            snapshot.SerenaAvailable,
            snapshot.SerenaError,
            warnings);

        if (issue is not null)
            return PrintTask(report, issue, json);

        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(report));
            return 0;
        }

        ConsoleOutput.Write(StatusText.Render(report));
        return 0;
    }

    private static int PrintTask(WorktreeStatusReport report, IssueId id, bool json)
    {
        var worktree = report.Worktrees.FirstOrDefault(entry => entry.IssueNumber == id.Number);
        if (worktree is null)
        {
            Console.Error.WriteLine($"issue-worktree: the tree of task {id.Normalized} not found");
            return 3;
        }

        var issueFile = IssueLocator.Find(worktree.Path, id).FirstOrDefault();
        var issueInDefault = issueFile is null
            ? IssueLocator.Find(report.DefaultPath, id).FirstOrDefault()
            : null;
        var hint = Hint(report, worktree, id, issueFile, issueInDefault);

        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(new TaskStatusReport(
                id.Normalized, worktree, issueFile?.RelativePath, issueInDefault?.RelativePath, hint)));
            return 0;
        }

        ConsoleOutput.Write(StatusText.RenderTask(
            new TaskStatusReport(id.Normalized, worktree, issueFile?.RelativePath, issueInDefault?.RelativePath, hint),
            report.BaseBranch));
        return 0;
    }

    private static string? Hint(
        WorktreeStatusReport report,
        WorktreeEntry worktree,
        IssueId id,
        LocatedIssue? issueFile,
        LocatedIssue? issueInDefault)
    {
        if (issueFile is null)
        {
            return issueInDefault is null
                ? $"the task file is neither in the tree nor in the main tree - check queue {id.Normalized}"
                : $"the task file is not in the tree, it is in the main tree ({issueInDefault.RelativePath}) - "
                  + $"the tree is behind {report.BaseBranch}; merge the base: issue-worktree sync {id.Normalized}";
        }

        if (worktree.Behind is > 0)
        {
            return $"the tree is behind {report.BaseBranch} by {worktree.Behind} commit(s) - "
                   + $"merge the base: issue-worktree sync {id.Normalized}";
        }

        return null;
    }
}
