namespace IssueWorktree.Features.Status;

/// <summary>One entry of `git worktree list --porcelain`.</summary>
public sealed record GitWorktreeEntry(
    string Path,
    string Head,
    string? Branch,
    bool Bare,
    bool Detached,
    string? LockedReason,
    string? PrunableReason);

/// <summary>
/// Parses `git worktree list --porcelain`: entries are separated by an empty line, fields by a
/// prefix. The path follows `worktree ` and may contain spaces, so only the first prefix is cut.
/// </summary>
public static class WorktreeListParser
{
    public static IReadOnlyList<GitWorktreeEntry> Parse(string porcelain)
    {
        var result = new List<GitWorktreeEntry>();
        var current = new List<string>();

        foreach (var rawLine in porcelain.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0)
            {
                AddCurrent(result, current);
                current.Clear();
                continue;
            }

            current.Add(line);
        }

        AddCurrent(result, current);
        return result;
    }

    private static void AddCurrent(List<GitWorktreeEntry> result, List<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        var path = "";
        var head = "";
        string? branch = null;
        var bare = false;
        var detached = false;
        string? locked = null;
        string? prunable = null;

        foreach (var line in lines)
        {
            if (line.StartsWith("worktree ", StringComparison.Ordinal))
            {
                path = line["worktree ".Length..];
            }
            else if (line.StartsWith("HEAD ", StringComparison.Ordinal))
            {
                head = line["HEAD ".Length..];
            }
            else if (line.StartsWith("branch refs/heads/", StringComparison.Ordinal))
            {
                branch = line["branch refs/heads/".Length..];
            }
            else if (line == "bare")
            {
                bare = true;
            }
            else if (line == "detached")
            {
                detached = true;
            }
            else if (line == "locked")
            {
                locked = "";
            }
            else if (line.StartsWith("locked ", StringComparison.Ordinal))
            {
                locked = line["locked ".Length..];
            }
            else if (line == "prunable")
            {
                prunable = "";
            }
            else if (line.StartsWith("prunable ", StringComparison.Ordinal))
            {
                prunable = line["prunable ".Length..];
            }
        }

        if (path.Length > 0)
        {
            result.Add(new GitWorktreeEntry(path, head, branch, bare, detached, locked, prunable));
        }
    }
}