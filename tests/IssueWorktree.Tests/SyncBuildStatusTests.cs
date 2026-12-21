using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Build;
using IssueWorktree.Features.Sync;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class SyncBuildStatusTests
{
    [Test]
    public async Task Python_tree_is_not_needed_without_warning()
    {
        using var repo = CreateRepo("pyproject.toml");
        repo.CreateWorktree("issue/194-test", "194-test");
        repo.Write("shared.txt", "main moved\n");
        repo.Commit("main move");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: false, CancellationToken.None);

        await Assert.That(result.Language).IsEqualTo("python");
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.NotNeeded);
        await Assert.That(result.Warnings).IsEmpty();
    }

    [Test]
    public async Task Dotnet_tree_without_build_command_is_skipped_with_warning()
    {
        using var repo = CreateRepo("App.slnx");
        repo.CreateWorktree("issue/194-test", "194-test");
        repo.Write("shared.txt", "main moved\n");
        repo.Commit("main move");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: false, CancellationToken.None);

        await Assert.That(result.Language).IsEqualTo("dotnet");
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(result.Warnings.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Already_up_to_date_reports_unknown_language_and_no_warning()
    {
        using var repo = CreateRepo("App.slnx");
        repo.CreateWorktree("issue/194-test", "194-test");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: false, CancellationToken.None);

        await Assert.That(result.AlreadyUpToDate).IsTrue();
        await Assert.That(result.Language).IsEqualTo(LanguageDetector.Unknown);
        await Assert.That(result.Build.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(result.Warnings).IsEmpty();
    }

    private static TempGitRepo CreateRepo(params string[] files)
    {
        var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write("shared.txt", "base\n");
        foreach (var file in files)
        {
            repo.Write(file, "{}");
        }

        repo.Commit("init");
        return repo;
    }

    private static SyncService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main");
}
