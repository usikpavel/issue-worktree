namespace IssueWorktree.Features.Build;

/// <summary>The language of a project directory, whether it needs a build and how to run it.</summary>
public sealed record LanguagePlan(
    string Language,
    bool NeedsBuild,
    string? BuildCommand,
    string WorkingDirectory,
    string TreeRoot)
{
    public const string Unknown = "unknown";

    public static LanguagePlan UnknownPlan(string workingDirectory)
        => new(Unknown, NeedsBuild: false, BuildCommand: null, workingDirectory, workingDirectory);

    /// <summary>
    /// The same plan for another tree with the same layout: a new worktree is a copy of the base,
    /// so the working directory moves with the tree while the command stays relative to it.
    /// </summary>
    public LanguagePlan Rebase(string newTreeRoot)
    {
        var newRoot = Path.GetFullPath(newTreeRoot);
        var relative = Path.GetRelativePath(TreeRoot, WorkingDirectory);
        var workingDirectory = Path.GetFullPath(Path.Combine(newRoot, relative));
        return this with { WorkingDirectory = workingDirectory, TreeRoot = newRoot };
    }
}

/// <summary>Language cannot be chosen or the project config is invalid: exit code and reason.</summary>
public sealed class LanguageException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

/// <summary>
/// Chooses the language of a task tree and the build command. The order is fixed:
/// 1. a directory described in `worktree.projects` takes language and command from there, no auto-detection;
/// 2. otherwise language markers are looked up in the solution directory and the tree root
///    (recursively, skipping service directories and directories described in the config);
/// 3. two different languages in one directory (or in the two scanned directories) - no guessing,
///    a refusal with a hint to describe the directory in `worktree.projects`;
/// 4. nothing found - `unknown`, build not needed.
/// </summary>
public static class LanguageDetector
{
    public const string Unknown = LanguagePlan.Unknown;
    public const string Dotnet = "dotnet";
    public const string Java = "java";
    public const string Rust = "rust";
    public const string Go = "go";
    public const string Python = "python";
    public const string TypeScript = "typescript";

    /// <summary>Service directories that never define the project language.</summary>
    static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Tools", "Temp", ".git", "node_modules", "bin", "obj", ".vs", ".serena", ".idea", "TestResults",
    };

    static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dotnet"] = Dotnet,
        ["java"] = Java,
        ["kotlin"] = Java,
        ["rust"] = Rust,
        ["go"] = Go,
        ["python"] = Python,
        ["typescript"] = TypeScript,
        ["javascript"] = TypeScript,
    };

    /// <summary>Languages that need a build before Serena reads the tree.</summary>
    public static bool NeedsBuild(string language)
        => language is Dotnet or Java or Rust or Go;

    public static LanguagePlan Detect(string treeRoot, HarnessConfig? config = null)
    {
        var root = Path.GetFullPath(treeRoot);
        config ??= HarnessConfig.Load(root);
        Validate(config);

        var solutionDirectory = SolutionDirectory(root, config);
        var candidates = new List<string> { root };
        if (solutionDirectory is not null && !SamePath(solutionDirectory, root))
            candidates.Add(solutionDirectory);

        var plans = new List<LanguagePlan>();
        foreach (var directory in candidates)
        {
            var configured = Configured(root, directory, config);
            if (configured is not null)
            {
                plans.Add(configured);
                continue;
            }

            var found = Scan(directory, root, config);
            if (found.Count == 0)
                continue;

            if (found.Count > 1)
            {
                throw new LanguageException(
                    2,
                    $"several languages found in {directory}: "
                    + string.Join(", ", found.Select(item => $"{item.Language} in {item.Directory}"))
                    + " - describe the directory in worktree.projects (.solodotnetharness/harness.json)");
            }

            plans.Add(PlanFor(found[0].Language, found[0].Directory, root, config));
        }

        if (plans.Count == 0)
            return LanguagePlan.UnknownPlan(root);

        var languages = plans.Select(plan => plan.Language).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (languages.Count > 1)
        {
            throw new LanguageException(
                2,
                $"several languages found ({string.Join(", ", plans.Select(plan => $"{plan.Language} in {plan.WorkingDirectory}"))}) - "
                + "describe the project directories in worktree.projects (.solodotnetharness/harness.json)");
        }

        return plans[0];
    }

    /// <summary>Every entry of `worktree.projects` must name a known language: a typo fails fast.</summary>
    static void Validate(HarnessConfig? config)
    {
        foreach (var project in config?.Projects ?? [])
        {
            if (!Aliases.ContainsKey(project.Language.Trim()))
            {
                throw new LanguageException(
                    1,
                    $"unknown language <{project.Language}> in worktree.projects; available: dotnet, java, rust, go, python, typescript");
            }
        }
    }

    static string? SolutionDirectory(string root, HarnessConfig? config)
    {
        if (config?.Solution is not { Length: > 0 } solution)
            return null;

        var full = Path.GetFullPath(Path.Combine(root, solution.Replace('/', Path.DirectorySeparatorChar)));
        var directory = Path.GetDirectoryName(full);
        if (directory is null || !Directory.Exists(directory))
            return null;

        return IsUnder(root, directory) ? directory : null;
    }

    static LanguagePlan? Configured(string root, string directory, HarnessConfig? config)
    {
        var relative = RelativePath(root, directory);
        var entry = config?.Projects.FirstOrDefault(project =>
            SameRelativePath(NormalizeRelative(project.Path), relative));
        if (entry is null)
            return null;

        var language = Aliases[entry.Language.Trim()];
        var projectDirectory = Path.GetFullPath(Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar)));
        if (entry.Build is not null)
        {
            return entry.Build.Length == 0
                ? new LanguagePlan(language, NeedsBuild: false, BuildCommand: null, projectDirectory, root)
                : new LanguagePlan(language, NeedsBuild: true, BuildCommand: entry.Build, projectDirectory, root);
        }

        return PlanFor(language, projectDirectory, root, config);
    }

    static LanguagePlan PlanFor(string language, string directory, string root, HarnessConfig? config)
        => new(language, NeedsBuild(language), DefaultCommand(root, directory, language, config), directory, root);

    static string? DefaultCommand(string root, string projectDirectory, string language, HarnessConfig? config)
    {
        switch (language)
        {
            case Dotnet:
                var launcher = Path.Combine(root, "Tools", "dotnet-build", "run.cmd");
                if (OperatingSystem.IsWindows() && File.Exists(launcher))
                {
                    var relativeLauncher = Path.GetRelativePath(projectDirectory, launcher);
                    return $"\"{relativeLauncher}\" build";
                }

                if (config?.Solution is { Length: > 0 } solution)
                {
                    var solutionPath = Path.GetFullPath(Path.Combine(root, solution.Replace('/', Path.DirectorySeparatorChar)));
                    var relative = Path.GetRelativePath(projectDirectory, solutionPath).Replace('\\', '/');
                    return $"dotnet build \"{relative}\"";
                }

                return null;
            case Java:
                var maven = File.Exists(Path.Combine(projectDirectory, "pom.xml"));
                if (maven)
                    return "mvn -q -DskipTests compile";
                return OperatingSystem.IsWindows() ? "gradlew.bat classes" : "./gradlew classes";
            case Rust:
                return "cargo check";
            case Go:
                return "go build ./...";
            default:
                return null;
        }
    }

    /// <summary>
    /// Scans a directory tree for language markers. Service directories and directories described
    /// in `worktree.projects` are skipped: a described directory has its own plan and never takes
    /// part in auto-detection.
    /// </summary>
    static List<(string Language, string Directory)> Scan(string directory, string root, HarnessConfig? config)
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Walk(directory, root, config, found);
        return found.Select(pair => (pair.Key, pair.Value)).ToList();
    }

    static void Walk(string directory, string root, HarnessConfig? config, Dictionary<string, string> found)
    {
        if (!SamePath(directory, root) && Configured(root, directory, config) is not null)
            return;

        foreach (var language in LanguagesIn(directory))
        {
            found.TryAdd(language, directory);
        }

        IEnumerable<string> subdirectories;
        try
        {
            subdirectories = Directory.EnumerateDirectories(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var subdirectory in subdirectories)
        {
            var name = Path.GetFileName(subdirectory);
            if (SkippedDirectories.Contains(name))
                continue;

            Walk(subdirectory, root, config, found);
        }
    }

    static List<string> LanguagesIn(string directory)
    {
        var markers = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
            .Select(file => Path.GetFileName(file))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var found = new List<string>();
        if (markers.Any(name => name.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
        {
            found.Add(Dotnet);
        }

        if (markers.Contains("pom.xml") || markers.Contains("build.gradle") || markers.Contains("build.gradle.kts"))
            found.Add(Java);
        if (markers.Contains("Cargo.toml"))
            found.Add(Rust);
        if (markers.Contains("go.mod"))
            found.Add(Go);
        if (markers.Contains("pyproject.toml") || markers.Contains("requirements.txt") || markers.Contains("setup.py"))
            found.Add(Python);
        if (markers.Contains("package.json"))
            found.Add(TypeScript);

        return found;
    }

    static string RelativePath(string root, string directory)
    {
        var relative = Path.GetRelativePath(root, directory).Replace('\\', '/');
        return NormalizeRelative(relative);
    }

    public static string NormalizeRelative(string path)
    {
        var normalized = path.Replace('\\', '/').Trim();
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];
        normalized = normalized.TrimEnd('/');
        return normalized.Length == 0 ? "." : normalized;
    }

    static bool SameRelativePath(string left, string right)
        => OperatingSystem.IsWindows()
            ? string.Equals(left, right, StringComparison.OrdinalIgnoreCase)
            : string.Equals(left, right, StringComparison.Ordinal);

    static bool SamePath(string left, string right)
        => string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    static bool IsUnder(string root, string directory)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return full.Equals(fullRoot, comparison)
               || full.StartsWith(fullRoot + Path.DirectorySeparatorChar, comparison);
    }
}