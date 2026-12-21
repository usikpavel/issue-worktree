namespace IssueWorktree.Features.Status;

/// <summary>A live Serena instance: the proxy reports it in `status --json`.</summary>
public sealed record SerenaInstance(int Port, int Pid, int MemoryMb, bool Listens, string Root);

/// <summary>One worktree in the `status` report.</summary>
public sealed record WorktreeEntry(
    string Path,
    string? Branch,
    string Head,
    bool IsDefault,
    bool IsForeign,
    bool Detached,
    bool Locked,
    bool Missing,
    int? Ahead,
    int? Behind,
    int Changes,
    IReadOnlyList<string> ChangeFiles,
    string? LastCommitDate,
    string? LastCommitSubject,
    int? IssueNumber,
    long TempFiles,
    long TempBytes,
    SerenaInstance? Serena,
    WorktreeState State);

/// <summary>`status <NNN>` report: one task tree and whether the task file is in it.</summary>
public sealed record TaskStatusReport(
    string Issue,
    WorktreeEntry Worktree,
    string? IssueFile,
    string? IssueFileInDefaultTree,
    string? Hint);

/// <summary>`status` report: worktrees, Serena instances (including orphans) and warnings.</summary>
public sealed record WorktreeStatusReport(
    string RepoRoot,
    string BaseBranch,
    string WorktreesRoot,
    string DefaultPath,
    IReadOnlyList<WorktreeEntry> Worktrees,
    IReadOnlyList<SerenaInstance> SerenaInstances,
    IReadOnlyList<SerenaInstance> OrphanSerena,
    bool SerenaAvailable,
    string? SerenaError,
    IReadOnlyList<string> Warnings);