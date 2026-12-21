namespace IssueWorktree.Common.Repo;

/// <summary>
/// Finds the repository root: the directory that holds the `.git` entry (a directory in the main
/// tree, a file in a linked worktree). Works for any git repository, with no extra marker files.
/// </summary>
public static class RepoLocator
{
    public const string DefaultMarker = ".git";
    public const string RepoEnvironmentVariable = "WORKTREE_REPO";

    public static string? Find(string startDirectory, string marker = DefaultMarker)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
            return null;

        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (HasMarker(directory.FullName, marker))
                return directory.FullName;

            directory = directory.Parent;
        }

        return null;
    }

    public static bool HasMarker(string directory, string marker = DefaultMarker)
        => File.Exists(Path.Combine(directory, marker)) || Directory.Exists(Path.Combine(directory, marker));

    /// <summary>
    /// Repository root in priority order: an explicit `--repo`, the `WORKTREE_REPO` environment
    /// variable (set by a launcher inside its tree), the current directory upward, then the exe
    /// directory. A global tool lives under `%USERPROFILE%\.dotnet\tools`, where no repository root
    /// can be found, so the exe directory is the last resort only.
    /// </summary>
    public static string? Resolve(
        string? repo,
        string? environmentRepo,
        string currentDirectory,
        string exeDirectory,
        string marker = DefaultMarker)
    {
        if (repo is { Length: > 0 })
            return Path.GetFullPath(repo);

        if (environmentRepo is { Length: > 0 })
            return Path.GetFullPath(environmentRepo);

        return Find(currentDirectory, marker) ?? Find(exeDirectory, marker);
    }
}
