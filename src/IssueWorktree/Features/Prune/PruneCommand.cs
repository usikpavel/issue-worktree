using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Features.Prune;

/// <summary>`prune` report: what was dead, what was removed, what the proxy did with Serena instances.</summary>
public sealed record PruneReport(
    bool DryRun,
    IReadOnlyList<string> Candidates,
    IReadOnlyList<string> Pruned,
    bool SerenaAvailable,
    int SerenaExitCode,
    string SerenaOutput,
    string? SerenaError);

/// <summary>
/// `prune`: `git worktree prune` for entries of manually removed worktrees and `serena-mcp-proxy prune`
/// for instances of dead roots. The proxy stops them by pid: a dead root cannot be stopped by path.
/// </summary>
public static class PruneCommand
{
    public static async Task<int> ExecuteAsync(
        string repoRoot,
        string baseBranch,
        string? worktreesRoot,
        bool dryRun,
        bool json,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var git = new GitClient(repoRoot, logger);
        var pruner = new WorktreePruner(git, baseBranch);
        var candidates = await pruner.FindMissingAsync(worktreesRoot, cancellationToken);
        await pruner.PruneAsync(dryRun, cancellationToken);

        var serena = SerenaClient.Default();
        var serenaRun = await serena.RunAsync(
            dryRun ? ["prune", "--dry-run"] : ["prune"],
            cancellationToken);

        var report = new PruneReport(
            dryRun,
            candidates.Select(worktree => worktree.Path).ToList(),
            dryRun ? [] : candidates.Select(worktree => worktree.Path).ToList(),
            serenaRun.Available,
            serenaRun.ExitCode,
            serenaRun.StdOut.Trim(),
            serenaRun.Error ?? (serenaRun.ExitCode != 0 ? serenaRun.StdErr.Trim() : null));

        if (json)
        {
            Console.WriteLine(JsonOutput.Serialize(report));
        }
        else
        {
            ConsoleOutput.Write(Render(report));
        }

        return report.SerenaAvailable && report.SerenaExitCode == 0 ? 0 : 6;
    }

    private static string Render(PruneReport report)
    {
        var lines = new List<string>
        {
            report.DryRun ? "worktree prune --dry-run (nothing is changed)" : "worktree prune",
        };

        if (report.Candidates.Count == 0)
        {
            lines.Add("  no dead entries");
        }
        else
        {
            lines.Add($"  {(report.DryRun ? "would prune" : "pruned")}: {report.Candidates.Count}");
            lines.AddRange(report.Candidates.Select(path => $"    {path}"));
        }

        if (!report.SerenaAvailable)
        {
            lines.Add($"serena: unavailable - {report.SerenaError}");
            return ConsoleOutput.Lines(lines);
        }

        lines.Add(report.SerenaExitCode == 0 ? "serena: ok" : $"serena: exit code {report.SerenaExitCode}");

        if (report.SerenaOutput.Length > 0)
        {
            lines.AddRange(report.SerenaOutput
                .Split('\n')
                .Select(line => $"  {line.TrimEnd('\r')}"));
        }

        if (report.SerenaExitCode != 0 && report.SerenaError is { Length: > 0 })
        {
            lines.Add($"  {report.SerenaError}");
        }

        return ConsoleOutput.Lines(lines);
    }
}
