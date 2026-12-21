using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Close;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class CloseServiceTests
{
    [Test]
    public async Task Closes_Merged_Worktree_And_Deletes_Branch()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-test");

        var result = await Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None);

        await Assert.That(result.Merged).IsTrue();
        await Assert.That(result.BranchDeleted).IsTrue();
        await Assert.That(Directory.Exists(worktreePath)).IsFalse();
        await Assert.That(repo.Git("branch", "--list", "issue/194-test").Trim()).IsEmpty();
        await Assert.That(result.SerenaStopped).IsFalse();
        await Assert.That(result.Warnings.Count > 0).IsTrue();
    }

    [Test]
    public async Task Refuses_Unmerged_Without_Force()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);

        var exception = await CatchAsync(() => Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(Directory.Exists(worktreePath)).IsTrue();

        var forced = await Service(repo).CloseAsync(
            "194", force: true, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None);

        await Assert.That(forced.BranchDeleted).IsTrue();
        await Assert.That(Directory.Exists(worktreePath)).IsFalse();
        await Assert.That(repo.Git("branch", "--list", "issue/194-test").Trim()).IsEmpty();
    }

    [Test]
    public async Task Refuses_Dirty_Without_Force()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-test");
        File.WriteAllText(Path.Combine(worktreePath, "dirty.txt"), "dirty");

        var exception = await CatchAsync(() => Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);

        await Service(repo).CloseAsync(
            "194", force: true, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None);

        await Assert.That(Directory.Exists(worktreePath)).IsFalse();
    }

    [Test]
    public async Task Refuses_Temp_Without_Discard()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-test");
        Directory.CreateDirectory(Path.Combine(worktreePath, "Temp"));
        File.WriteAllText(Path.Combine(worktreePath, "Temp", "scratch.txt"), "scratch");

        var exception = await CatchAsync(() => Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(exception.Message).Contains("--discard-temp");

        var result = await Service(repo).CloseAsync(
            "194", force: false, discardTemp: true, keepBranch: false, dryRun: false, CancellationToken.None);

        await Assert.That(result.DiscardedTemp.Count).IsEqualTo(1);
        await Assert.That(Directory.Exists(worktreePath)).IsFalse();
    }

    [Test]
    public async Task Dry_Run_Does_Not_Change_Anything()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-test");

        var result = await Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: false, dryRun: true, CancellationToken.None);

        await Assert.That(result.DryRun).IsTrue();
        await Assert.That(result.Actions.Count > 0).IsTrue();
        await Assert.That(Directory.Exists(worktreePath)).IsTrue();
        await Assert.That(repo.Git("branch", "--list", "issue/194-test").Trim().Length > 0).IsTrue();
    }

    [Test]
    public async Task Keeps_Branch_With_Flag()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-test");

        var result = await Service(repo).CloseAsync(
            "194", force: false, discardTemp: false, keepBranch: true, dryRun: false, CancellationToken.None);

        await Assert.That(result.BranchDeleted).IsFalse();
        await Assert.That(Directory.Exists(worktreePath)).IsFalse();
        await Assert.That(repo.Git("branch", "--list", "issue/194-test").Trim().Length > 0).IsTrue();
    }

    [Test]
    public async Task Refuses_When_Worktree_Holds_Another_Task_Branch()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/193-test", "193-test");
        repo.Git("-C", worktreePath, "switch", "-c", "issue/194-other");
        CommitFeature(worktreePath);
        repo.Git("merge", "--no-ff", "--no-edit", "issue/194-other");

        var exception = await CatchAsync(() => Service(repo).CloseAsync(
            "193", force: false, discardTemp: false, keepBranch: false, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(exception.Message).Contains("issue/194-other");
        await Assert.That(Directory.Exists(worktreePath)).IsTrue();
        await Assert.That(repo.Git("branch", "--list", "issue/194-other").Trim().Length > 0).IsTrue();
    }

    private static void CommitFeature(string worktreePath)
    {
        File.WriteAllText(Path.Combine(worktreePath, "feature.txt"), "feature\n");
        var git = new GitClient(worktreePath);
        git.RunAsync(CancellationToken.None, "add", "-A").GetAwaiter().GetResult();
        git.RunAsync(CancellationToken.None, "commit", "-m", "feature").GetAwaiter().GetResult();
    }

    private static TempGitRepo CreateRepo()
    {
        var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write(".gitignore", "Temp/\nbin/\n");
        repo.Write("shared.txt", "base\n");
        repo.Commit("init");
        return repo;
    }

    private static CloseService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main", new SerenaClient(Path.Combine(repo.Root, "missing-proxy.cmd")));

    private static async Task<CloseException?> CatchAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (CloseException ex)
        {
            return ex;
        }
    }
}
