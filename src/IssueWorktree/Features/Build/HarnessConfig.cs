using System.Text.Json;

namespace IssueWorktree.Features.Build;

/// <summary>One project described in `worktree.projects` of `.solodotnetharness/harness.json`.</summary>
public sealed record ProjectConfig(string Path, string Language, string? Build);

/// <summary>
/// Optional project configuration: `.solodotnetharness/harness.json` in the repository root.
/// Only three fields matter to this tool: `solution` (the main solution path), `baseBranch` (the base
/// branch of tasks, `dev` by default) and `worktree.projects` (language and build command per directory).
/// A missing file means auto-detection only.
/// </summary>
public sealed record HarnessConfig(string? Solution, IReadOnlyList<ProjectConfig> Projects, string? BaseBranch = null)
{
    public static readonly HarnessConfig Empty = new(null, []);

    public const string RelativePath = ".solodotnetharness/harness.json";

    /// <summary>Reads the config from the tree; null when the file is missing.</summary>
    public static HarnessConfig? Load(string treeRoot)
    {
        var path = Path.Combine(treeRoot, ".solodotnetharness", "harness.json");
        if (!File.Exists(path))
            return null;

        HarnessConfigDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<HarnessConfigDto>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            throw new LanguageException(1, $"{RelativePath}: invalid JSON - {ex.Message}");
        }

        if (dto is null)
            return Empty;

        if (dto.BaseBranch is not null && string.IsNullOrWhiteSpace(dto.BaseBranch))
        {
            throw new LanguageException(1, $"{RelativePath}: baseBranch is empty");
        }

        var projects = (dto.Worktree?.Projects ?? [])
            .Select(item => new ProjectConfig(item.Path ?? "", item.Language ?? "", item.Build))
            .ToList();
        return new HarnessConfig(
            string.IsNullOrWhiteSpace(dto.Solution) ? null : dto.Solution,
            projects,
            string.IsNullOrWhiteSpace(dto.BaseBranch) ? null : dto.BaseBranch.Trim());
    }

    /// <summary>
    /// Base branch: an explicit `--base` wins; then `baseBranch` from harness.json; then the settings
    /// fallback (appsettings, `dev` by default).
    /// </summary>
    public static string ResolveBaseBranch(string repoRoot, string? explicitBase, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(explicitBase))
            return explicitBase.Trim();

        var configured = Load(repoRoot)?.BaseBranch;
        return string.IsNullOrWhiteSpace(configured) ? fallback : configured.Trim();
    }

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    sealed class HarnessConfigDto
    {
        public string? Solution { get; set; }

        public string? BaseBranch { get; set; }

        public WorktreeDto? Worktree { get; set; }
    }

    sealed class WorktreeDto
    {
        public List<ProjectDto>? Projects { get; set; }
    }

    sealed class ProjectDto
    {
        public string? Path { get; set; }

        public string? Language { get; set; }

        public string? Build { get; set; }
    }
}
