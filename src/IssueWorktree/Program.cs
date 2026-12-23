using System.CommandLine;
using Microsoft.Extensions.Logging;
using IssueWorktree.Common.Repo;
using IssueWorktree.Common;
using IssueWorktree.Common.Logging;
using IssueWorktree.Common.Text;
using IssueWorktree.Features.Accept;
using IssueWorktree.Features.Build;
using IssueWorktree.Features.Close;
using IssueWorktree.Features.CleanTemp;
using IssueWorktree.Features.Merge;
using IssueWorktree.Features.Prune;
using IssueWorktree.Features.Start;
using IssueWorktree.Features.Status;
using IssueWorktree.Features.Sync;

ConsoleOutput.Utf8();

var settings = LoadSettings();
var root = new RootCommand("issue-worktree - git worktrees for issue tasks");
root.Subcommands.Add(BuildStatusCommand(settings));
root.Subcommands.Add(BuildPruneCommand(settings));
root.Subcommands.Add(BuildStartCommand(settings));
root.Subcommands.Add(BuildSyncCommand(settings));
root.Subcommands.Add(BuildMergeCommand(settings));
root.Subcommands.Add(BuildAcceptCommand(settings));
root.Subcommands.Add(BuildCloseCommand(settings));
root.Subcommands.Add(BuildPathCommand(settings));
root.Subcommands.Add(BuildCleanTempCommand(settings));
root.SetAction(_ =>
{
    root.Parse(["--help"]).Invoke();
    return 1;
});

try
{
    return await root.Parse(args).InvokeAsync(
        new InvocationConfiguration { EnableDefaultExceptionHandler = false },
        CancellationToken.None);
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("issue-worktree: cancelled");
    return 1;
}
catch (GitException ex)
{
    Console.Error.WriteLine($"issue-worktree: {ex.Message}");
    return 4;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"issue-worktree: {ex.Message}");
    return 1;
}

static Command BuildStatusCommand(WorktreeSettings settings)
{
    var command = new Command("status", "State of task worktrees and Serena instances.");
    var number = new Argument<string?>("number")
    {
        Description = "Task number - show only its tree and whether the task file is in it.",
        Arity = ArgumentArity.ZeroOrOne,
    };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var worktreesRoot = WorktreesRootOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(worktreesRoot);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await StatusCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(worktreesRoot) ?? settings.WorktreesRoot,
            parse.GetValue(number),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.status"),
            cancellationToken);
    });

    return command;
}

static Command BuildCleanTempCommand(WorktreeSettings settings)
{
    var command = new Command("clean-temp", "Remove old files from the Temp directory of a task worktree.");
    var number = new Argument<string>("number") { Description = "Task number: 42." };
    var olderThan = new Option<int>("--older-than")
    {
        Description = "How many days to keep files (default 7).",
        DefaultValueFactory = _ => 7,
    };
    var dryRun = new Option<bool>("--dry-run") { Description = "Only show what would be removed." };
    var repo = RepoOption();
    var worktreesRoot = WorktreesRootOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(olderThan);
    command.Options.Add(dryRun);
    command.Options.Add(repo);
    command.Options.Add(worktreesRoot);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction((parse, cancellationToken) =>
    {
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return CleanTempCommand.ExecuteAsync(
            repoRoot,
            parse.GetValue(worktreesRoot) ?? settings.WorktreesRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, null, settings.BaseBranch),
            parse.GetValue(number) ?? "",
            parse.GetValue(olderThan),
            parse.GetValue(dryRun),
            parse.GetValue(json),
            cancellationToken);
    });

    return command;
}

static Command BuildPruneCommand(WorktreeSettings settings)
{
    var command = new Command("prune", "Remove entries of manually removed worktrees and instances of dead roots.");
    var dryRun = new Option<bool>("--dry-run") { Description = "Only show what would be removed." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var worktreesRoot = WorktreesRootOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Options.Add(dryRun);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(worktreesRoot);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await PruneCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(worktreesRoot) ?? settings.WorktreesRoot,
            parse.GetValue(dryRun),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.prune"),
            cancellationToken);
    });

    return command;
}

static Command BuildStartCommand(WorktreeSettings settings)
{
    var command = new Command("start", "Create a task workspace: branch, worktree, task file, build.");
    var number = new Argument<string>("number") { Description = "Task number: 42 or 42.2." };
    var slug = new Option<string?>("--slug") { Description = "Slug of the branch and directory: 2-3 English words (default - transliteration of the title)." };
    var branch = new Option<string?>("--branch") { Description = "Branch name (default - issue/<NNN>-<slug>)." };
    var noBuild = new Option<bool>("--no-build") { Description = "Do not build the tree." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var worktreesRoot = WorktreesRootOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(slug);
    command.Options.Add(branch);
    command.Options.Add(noBuild);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(worktreesRoot);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await StartCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(number) ?? "",
            parse.GetValue(slug),
            parse.GetValue(branch),
            parse.GetValue(worktreesRoot) ?? settings.WorktreesRoot,
            parse.GetValue(noBuild),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.start"),
            cancellationToken);
    });

    return command;
}

static Command BuildSyncCommand(WorktreeSettings settings)
{
    var command = new Command("sync", "Merge the base into the task branch and build the tree.");
    var number = new Argument<string?>("number")
    {
        Description = "Task number (default - the tree of the current directory).",
        Arity = ArgumentArity.ZeroOrOne,
    };
    var path = new Option<string?>("--path") { Description = "Path of the worktree." };
    var abort = new Option<bool>("--abort") { Description = "Abort an unfinished merge." };
    var noBuild = new Option<bool>("--no-build") { Description = "Do not build the tree." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(path);
    command.Options.Add(abort);
    command.Options.Add(noBuild);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await SyncCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(number),
            parse.GetValue(path),
            parse.GetValue(abort),
            parse.GetValue(noBuild),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.sync"),
            cancellationToken);
    });

    return command;
}

static Command BuildMergeCommand(WorktreeSettings settings)
{
    var command = new Command("merge", "Merge the task branch into the base from the main tree (--no-ff).");
    var number = new Argument<string>("number") { Description = "Task number." };
    var allowBehind = new Option<bool>("--allow-behind")
    {
        Description = "Merge even if the branch is behind the base.",
    };
    var dryRun = new Option<bool>("--dry-run") { Description = "Only check what would be merged." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(allowBehind);
    command.Options.Add(dryRun);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await MergeCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(number) ?? "",
            parse.GetValue(allowBehind),
            parse.GetValue(dryRun),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.merge"),
            cancellationToken);
    });

    return command;
}

static Command BuildCloseCommand(WorktreeSettings settings)
{
    var command = new Command("close", "Remove a task worktree: Serena, tree, branch.");
    var number = new Argument<string>("number") { Description = "Task number." };
    var force = new Option<bool>("--force")
    {
        Description = "Remove even an unmerged branch or a dirty tree (losses are printed).",
    };
    var discardTemp = new Option<bool>("--discard-temp")
    {
        Description = "Remove together with the content of Temp/.",
    };
    var keepBranch = new Option<bool>("--keep-branch") { Description = "Keep the branch." };
    var dryRun = new Option<bool>("--dry-run") { Description = "Only show the plan." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(force);
    command.Options.Add(discardTemp);
    command.Options.Add(keepBranch);
    command.Options.Add(dryRun);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await CloseCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(number) ?? "",
            parse.GetValue(force),
            parse.GetValue(discardTemp),
            parse.GetValue(keepBranch),
            parse.GetValue(dryRun),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.close"),
            cancellationToken);
    });

    return command;
}

static Command BuildAcceptCommand(WorktreeSettings settings)
{
    var command = new Command("accept", "After review: merge the branch into the base and remove the tree (--done - move the file to Done).");
    var number = new Argument<string>("number") { Description = "Task number." };
    var keepWorktree = new Option<bool>("--keep-worktree") { Description = "Stop after the merge." };
    var discardTemp = new Option<bool>("--discard-temp") { Description = "Remove together with the content of Temp/." };
    var dryRun = new Option<bool>("--dry-run") { Description = "Only check what would be merged." };
    var done = new Option<bool>("--done") { Description = "Move the task file from Review to Issues/Done." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(keepWorktree);
    command.Options.Add(discardTemp);
    command.Options.Add(dryRun);
    command.Options.Add(done);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await AcceptCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(number) ?? "",
            parse.GetValue(keepWorktree),
            parse.GetValue(discardTemp),
            parse.GetValue(dryRun),
            parse.GetValue(done),
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.accept"),
            cancellationToken);
    });

    return command;
}

static Command BuildPathCommand(WorktreeSettings settings)
{
    var command = new Command("path", "Path of a task worktree and the root value for Serena calls.");
    var number = new Argument<string>("number") { Description = "Task number: 42 or 42.2." };
    var repo = RepoOption();
    var baseBranch = BaseOption();
    var worktreesRoot = WorktreesRootOption();
    var json = JsonOption();
    var log = LogOption();
    var logLevel = LogLevelOption();
    command.Arguments.Add(number);
    command.Options.Add(repo);
    command.Options.Add(baseBranch);
    command.Options.Add(worktreesRoot);
    command.Options.Add(json);
    command.Options.Add(log);
    command.Options.Add(logLevel);

    command.SetAction(async (parse, cancellationToken) =>
    {
        using var loggerFactory = CreateLoggerFactory(parse.GetValue(log), parse.GetValue(logLevel));
        var repoRoot = ResolveRepo(parse.GetValue(repo));
        return await IssueWorktree.Features.Locate.PathCommand.ExecuteAsync(
            repoRoot,
            HarnessConfig.ResolveBaseBranch(repoRoot, parse.GetValue(baseBranch), settings.BaseBranch),
            parse.GetValue(worktreesRoot) ?? settings.WorktreesRoot,
            parse.GetValue(number) ?? "",
            parse.GetValue(json),
            loggerFactory.CreateLogger("worktree.path"),
            cancellationToken);
    });

    return command;
}

static string ResolveRepo(string? repo)
    => RepoLocator.Resolve(
           repo,
           Environment.GetEnvironmentVariable(RepoLocator.RepoEnvironmentVariable),
           Directory.GetCurrentDirectory(),
           AppContext.BaseDirectory)
       ?? throw new DirectoryNotFoundException(
           "repository root not found (.git); pass --repo or set WORKTREE_REPO");

/// <summary>
/// Tool settings: `appsettings.json` next to the exe (the package template) and
/// `appsettings.Local.json` in the stable per-user directory (never inside the versioned package store).
/// </summary>
static WorktreeSettings LoadSettings()
    => WorktreeSettings.LoadForTree(
        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
        WorktreeSettings.AppDataDirectory());

static ILoggerFactory CreateLoggerFactory(string? logPath, LogLevel level)
{
    if (logPath is { Length: > 0 })
    {
        var writer = new StreamWriter(Path.GetFullPath(logPath), append: true) { AutoFlush = true };
        return LoggerFactory.Create(builder => builder
            .SetMinimumLevel(level)
            .AddProvider(new TextWriterLoggerProvider(writer, level)));
    }

    return LoggerFactory.Create(builder => builder
        .SetMinimumLevel(level)
        .AddProvider(new TextWriterLoggerProvider(Console.Error, level)));
}

static Option<string?> RepoOption() => new("--repo")
{
    Description = "Repository root (default: WORKTREE_REPO, the current directory upward to .git, then the exe directory).",
};

static Option<string?> BaseOption() => new("--base", "-b")
{
    Description = "Base branch: merged and behind are counted against it (default: baseBranch from harness.json, then appsettings, then dev).",
};

static Option<string?> WorktreesRootOption() => new("--worktrees-root")
{
    Description = "Root of worktrees (default: the sibling directory .<repository> worktrees).",
};

static Option<bool> JsonOption() => new("--json") { Description = "Print JSON." };

static Option<string?> LogOption() => new("--log")
{
    Description = "Log file (default: the log goes to stderr).",
};

static Option<LogLevel> LogLevelOption() => new("--log-level")
{
    Description = "Minimum log level: Trace, Debug, Information, Warning, Error.",
    DefaultValueFactory = _ => LogLevel.Information,
};
