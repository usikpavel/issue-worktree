using IssueWorktree.Common.Text;

namespace IssueWorktree.Features.Status;

/// <summary>
/// Text of `status` and `status NNN` reports. A report is assembled whole and printed in one call:
/// a host can lose the tail when a tool writes many small lines and exits at once.
/// </summary>
public static class StatusText
{
    public static string Render(WorktreeStatusReport report)
    {
        var lines = new List<string>
        {
            $"worktree status (base: {report.BaseBranch})",
            $"repo: {report.RepoRoot}",
            $"default tree: {report.DefaultPath}",
            $"worktrees root: {report.WorktreesRoot}",
            string.Empty,
        };

        foreach (var worktree in report.Worktrees)
        {
            lines.Add(Header(worktree));
            lines.Add($"  path: {worktree.Path}");
            lines.Add($"  {Details(worktree)}");

            if (worktree.LastCommitDate is not null)
            {
                lines.Add($"  last: {worktree.LastCommitDate}  {worktree.LastCommitSubject}");
            }

            if (worktree.ChangeFiles.Count > 0)
            {
                lines.Add($"  changes: {string.Join("; ", worktree.ChangeFiles.Take(5))}");
            }

            if (worktree.Serena is not null)
            {
                lines.Add($"  serena: {Serena(worktree.Serena)}");
            }

            lines.Add(string.Empty);
        }

        lines.Add($"summary: {Summary(report.Worktrees)}");

        if (report.Warnings.Count > 0)
        {
            lines.Add($"warnings: {report.Warnings.Count}");
            lines.AddRange(report.Warnings.Select(warning => $"  warning: {warning}"));
        }

        if (!report.SerenaAvailable)
        {
            lines.Add($"serena: unavailable - {report.SerenaError}");
            return ConsoleOutput.Lines(lines);
        }

        lines.Add($"serena: {report.SerenaInstances.Count} instance(s), orphan {report.OrphanSerena.Count}");
        lines.AddRange(report.OrphanSerena.Select(
            orphan => $"  orphan: port {orphan.Port}, pid {orphan.Pid}, root {orphan.Root}"));

        return ConsoleOutput.Lines(lines);
    }

    /// <summary>`status NNN` report: the report does not keep the base branch - the command passes it.</summary>
    public static string RenderTask(TaskStatusReport report, string baseBranch)
    {
        var worktree = report.Worktree;
        var lines = new List<string>
        {
            $"worktree status {report.Issue} (base: {baseBranch})",
            Header(worktree),
            $"  path: {worktree.Path}",
            $"  {Details(worktree)}",
        };

        if (worktree.LastCommitDate is not null)
        {
            lines.Add($"  last: {worktree.LastCommitDate}  {worktree.LastCommitSubject}");
        }

        if (worktree.ChangeFiles.Count > 0)
        {
            lines.Add($"  changes: {string.Join("; ", worktree.ChangeFiles.Take(5))}");
        }

        lines.Add($"  issue: {report.IssueFile ?? "(not in the tree)"}");
        if (report.IssueFileInDefaultTree is not null)
        {
            lines.Add($"  issue in default tree: {report.IssueFileInDefaultTree}");
        }

        if (worktree.Serena is not null)
        {
            lines.Add($"  serena: {Serena(worktree.Serena)}");
        }

        if (report.Hint is not null)
        {
            lines.Add($"  note: {report.Hint}");
        }

        return ConsoleOutput.Lines(lines);
    }

    static string Header(WorktreeEntry worktree)
        => $"[{WorktreeStateClassifier.ToText(worktree.State)}] {worktree.Branch ?? "(detached)"}";

    static string Serena(SerenaInstance serena)
        => $"port {serena.Port}, pid {serena.Pid}" + (serena.Listens ? "" : ", port lost");

    static string Details(WorktreeEntry worktree)
    {
        var parts = new List<string>();
        if (!worktree.IsDefault)
        {
            parts.Add($"ahead: {worktree.Ahead?.ToString() ?? "?"}");
            parts.Add($"behind: {worktree.Behind?.ToString() ?? "?"}");
        }

        parts.Add($"changes: {worktree.Changes}");
        parts.Add($"temp: {worktree.TempFiles} file(s), {Bytes(worktree.TempBytes)}");
        return string.Join("  ", parts);
    }

    static string Summary(IReadOnlyList<WorktreeEntry> worktrees)
    {
        var nonDefault = worktrees.Where(worktree => !worktree.IsDefault).ToList();
        var counts = nonDefault
            .GroupBy(worktree => worktree.State)
            .ToDictionary(group => group.Key, group => group.Count());

        var parts = new List<string> { $"total {nonDefault.Count}" };
        foreach (var state in new[]
                 {
                     WorktreeState.CanClose,
                     WorktreeState.InWork,
                     WorktreeState.MergedDirty,
                     WorktreeState.Missing,
                     WorktreeState.Locked,
                     WorktreeState.Detached,
                     WorktreeState.Foreign,
                 })
        {
            parts.Add($"{WorktreeStateClassifier.ToText(state)} {counts.GetValueOrDefault(state)}");
        }

        return string.Join(", ", parts);
    }

    static string Bytes(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / (1024.0 * 1024.0):0.#} MB",
        >= 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes} B",
    };
}
