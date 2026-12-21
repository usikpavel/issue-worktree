namespace IssueWorktree.Features.Status;

/// <summary>State of a worktree: it decides whether the tree can be removed.</summary>
public enum WorktreeState
{
    Default,
    CanClose,
    MergedDirty,
    InWork,
    Detached,
    Missing,
    Locked,
    Foreign,
}

/// <summary>
/// Classification of a worktree. Order matters: the main tree is never closed, foreign trees
/// (outside the configured root) are only shown, a missing directory is a candidate for `prune`.
/// </summary>
public static class WorktreeStateClassifier
{
    public static WorktreeState Classify(
        bool isDefault,
        bool isForeign,
        bool missing,
        bool detached,
        bool locked,
        int? ahead,
        int changes)
    {
        if (isDefault) return WorktreeState.Default;
        if (isForeign) return WorktreeState.Foreign;
        if (missing) return WorktreeState.Missing;
        if (detached) return WorktreeState.Detached;
        if (locked) return WorktreeState.Locked;
        if (ahead is > 0) return WorktreeState.InWork;
        if (changes > 0) return WorktreeState.MergedDirty;
        return WorktreeState.CanClose;
    }

    public static string ToText(WorktreeState state) => state switch
    {
        WorktreeState.Default => "default",
        WorktreeState.CanClose => "can-close",
        WorktreeState.MergedDirty => "merged-dirty",
        WorktreeState.InWork => "in-work",
        WorktreeState.Detached => "detached",
        WorktreeState.Missing => "missing",
        WorktreeState.Locked => "locked",
        WorktreeState.Foreign => "foreign",
        _ => state.ToString(),
    };
}