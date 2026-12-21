using System.Text.Json;
using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;
using IssueWorktree.Features.Start;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class StartBuildStatusTests
{
    [Test]
    public async Task Dotnet_tree_without_build_command_is_skipped_with_warning()
    {
        using var repo = CreateRepo("App.slnx");
        var service = Service(repo);

        var result = await service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: false, CancellationToken.None);

        await Assert.That(result.Language).IsEqualTo("dotnet");
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(result.Warnings.Count).IsEqualTo(1);
        await Assert.That(result.BuildCommand).IsNull();
    }

    [Test]
    public async Task Python_tree_is_not_needed_without_warning()
    {
        using var repo = CreateRepo("pyproject.toml");
        var service = Service(repo);

        var result = await service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: false, CancellationToken.None);

        await Assert.That(result.Language).IsEqualTo("python");
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.NotNeeded);
        await Assert.That(result.Warnings).IsEmpty();
        await Assert.That(result.BuildCommand).IsNull();
    }

    [Test]
    public async Task No_build_flag_on_dotnet_is_skipped_with_warning()
    {
        using var repo = CreateRepo("App.slnx");
        var service = Service(repo);

        var result = await service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(result.Warnings.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Two_languages_refuse_start_with_hint()
    {
        using var repo = CreateRepo("App.slnx", "package.json");
        var service = Service(repo);

        var error = await CatchLanguageAsync(() => service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(error).IsNotNull();
        await Assert.That(error!.Code).IsEqualTo(2);
        await Assert.That(error.Message).Contains("worktree.projects");
    }

    [Test]
    public async Task Config_project_overrides_auto_detection()
    {
        using var repo = CreateRepo("package.json");
        repo.Write(
            ".solodotnetharness/harness.json",
            """
            {
              "worktree": {
                "projects": [
                  { "path": ".", "language": "python" }
                ]
              }
            }
            """);
        repo.Commit("config");
        var service = Service(repo);

        var result = await service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: false, CancellationToken.None);

        await Assert.That(result.Language).IsEqualTo("python");
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.NotNeeded);
        await Assert.That(result.Warnings).IsEmpty();
    }

    [Test]
    public async Task Json_contains_language_build_command_and_warnings()
    {
        using var repo = CreateRepo("App.slnx");
        var service = Service(repo);

        var result = await service.StartAsync(
            "192", "app", null, repo.WorktreesRoot, noBuild: false, CancellationToken.None);
        var json = JsonOutput.Serialize(result);

        await Assert.That(json).Contains("\"language\": \"dotnet\"");
        await Assert.That(json).Contains("\"buildCommand\": null");
        await Assert.That(json).Contains("\"warnings\": [");
    }

    private static TempGitRepo CreateRepo(params string[] files)
    {
        var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write("Issues/Backlog/192. Feat - app.md", "# 192. Feat - app\n");
        foreach (var file in files)
        {
            repo.Write(file, "{}");
        }

        repo.Commit("init");
        return repo;
    }

    private static StartService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main");

    private static async Task<LanguageException?> CatchLanguageAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (LanguageException ex)
        {
            return ex;
        }
    }
}
