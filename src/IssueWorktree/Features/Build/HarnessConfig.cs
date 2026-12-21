using System.Text.Json;

namespace IssueWorktree.Features.Build;

/// <summary>One project described in `worktree.projects` of `.solodotnetharness/harness.json`.</summary>
public sealed record ProjectConfig(string Path, string Language, string? Build);

/// <summary>
/// Optional project configuration: `.solodotnetharness/harness.json` in the repository root.
/// Only two fields matter to this tool: `solution` (the main solution path) and `worktree.projects`
/// (language and build command per directory). A missing file means auto-detection only.
/// </summary>
public sealed record HarnessConfig(string? Solution, IReadOnlyList<ProjectConfig> Projects)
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

        var projects = (dto.Worktree?.Projects ?? [])
            .Select(item => new ProjectConfig(item.Path ?? "", item.Language ?? "", item.Build))
            .ToList();
        return new HarnessConfig(
            string.IsNullOrWhiteSpace(dto.Solution) ? null : dto.Solution,
            projects);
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
