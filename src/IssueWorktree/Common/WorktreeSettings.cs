using System.Text.Json;

namespace IssueWorktree.Common;

/// <summary>
/// Tool settings: `appsettings.json` next to the exe, command-line options override it.
/// An empty <see cref="WorktreesRoot"/> means "the sibling directory .&lt;repo&gt; worktrees".
/// </summary>
public sealed record WorktreeSettings
{
    public string WorktreesRoot { get; init; } = "";

    public string BaseBranch { get; init; } = "dev";

    public static WorktreeSettings Load(string? localDirectory = null)
        => LoadFrom(AppContext.BaseDirectory, localDirectory);

    /// <summary>
    /// Settings of a task tree, launched through a launcher inside the tree. The package template
    /// (`appsettings.json`) is used, and local settings come from the stable per-user directory:
    /// a global tool lives in a versioned store that changes on every update.
    /// </summary>
    internal static WorktreeSettings LoadForTree(string exeDirectory, string localDirectory)
        => LoadFrom(exeDirectory, localDirectory);

    /// <summary>
    /// Stable directory of local settings outside the package:
    /// `%LOCALAPPDATA%\issue-worktree` on Windows, `$XDG_CONFIG_HOME/issue-worktree` (or
    /// `~/.config/issue-worktree`) on Unix. `ISSUE_WORKTREE_LOCAL_DIR` overrides it (tests).
    /// </summary>
    public static string AppDataDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR");
        if (!string.IsNullOrWhiteSpace(overridden))
            return overridden;

        if (OperatingSystem.IsWindows())
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local))
                local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
            return Path.Combine(local, "issue-worktree");
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
            return Path.Combine(xdg, "issue-worktree");

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "issue-worktree");
    }

    /// <summary>
    /// Reads `appsettings.json` and then `appsettings.Local.json` over it: the local file is not in
    /// git and overrides only non-empty fields. The machine-specific root of worktrees lives there.
    /// </summary>
    internal static WorktreeSettings LoadFrom(string directory, string? localDirectory = null)
    {
        var settings = Read(Path.Combine(directory, "appsettings.json")) ?? new WorktreeSettings();
        if (localDirectory is not null)
        {
            settings = Apply(settings, Read(Path.Combine(localDirectory, "appsettings.Local.json")));
        }

        return settings;
    }

    static WorktreeSettings Apply(WorktreeSettings settings, WorktreeSettings? local)
    {
        if (local is null)
            return settings;

        return settings with
        {
            WorktreesRoot = string.IsNullOrWhiteSpace(local.WorktreesRoot)
                ? settings.WorktreesRoot
                : local.WorktreesRoot,
            BaseBranch = string.IsNullOrWhiteSpace(local.BaseBranch)
                ? settings.BaseBranch
                : local.BaseBranch,
        };
    }

    static WorktreeSettings? Read(string path)
    {
        if (!File.Exists(path))
            return null;

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<WorktreeSettings>(File.ReadAllText(path), options);
    }

    /// <summary>
    /// Default root of worktrees - the sibling directory ".&lt;repository name&gt; worktrees":
    /// &lt;repo&gt; becomes .&lt;repo&gt; worktrees. The path is not hardcoded: it follows the
    /// location of the repository.
    /// </summary>
    public static string DefaultWorktreesRoot(string defaultTreePath)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(defaultTreePath));
        var parent = Path.GetDirectoryName(path)
            ?? throw new DirectoryNotFoundException($"could not find the parent directory of {path}");

        return Path.Combine(parent, "." + Path.GetFileName(path) + " worktrees");
    }
}
