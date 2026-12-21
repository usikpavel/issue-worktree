namespace IssueWorktree.Features.Build;

/// <summary>Result of building a task tree.</summary>
public enum BuildStatus
{
    Ok,
    PartialCom,
    Failed,
    Skipped,
    NotNeeded,
}

/// <summary>Build result of the tree: status, command exit code and error lines.</summary>
public sealed record BuildReport(BuildStatus Status, int ExitCode, IReadOnlyList<string> Errors);

/// <summary>Build status as text for the output and `--json`.</summary>
public static class BuildStatusText
{
    public static string ToText(BuildStatus status) => status switch
    {
        BuildStatus.Ok => "ok",
        BuildStatus.PartialCom => "partial-com",
        BuildStatus.Failed => "failed",
        BuildStatus.Skipped => "skipped",
        BuildStatus.NotNeeded => "not-needed",
        _ => status.ToString(),
    };
}
