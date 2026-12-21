using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class WorktreeWarningsTests
{
    [Test]
    public async Task Reports_Mismatch_And_Unmerged_Branch_Without_Worktree()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/193-test", "193-test");
        repo.Git("-C", worktreePath, "switch", "-c", "issue/194-other");
        CommitFeature(worktreePath);
        repo.Git("-C", worktreePath, "branch", "issue/195-stray");

        var warnings = await WarningsAsync(repo);

        await Assert.That(warnings.Count).IsEqualTo(2);
        await Assert.That(warnings[0]).Contains("193");
        await Assert.That(warnings[0]).Contains("issue/194-other");
        await Assert.That(warnings[1]).Contains("issue/195-stray");
    }

    [Test]
    public async Task Reports_Worktree_Behind_Base_With_Sync_Command()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/193-test", "193-test");
        repo.Write("base.txt", "next\n");
        repo.Commit("base moves");

        var warnings = await WarningsAsync(repo);

        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0]).Contains("behind");
        await Assert.That(warnings[0]).Contains("sync 193");
    }

    [Test]
    public async Task No_Warnings_When_Branch_Matches_Directory_And_Nothing_Is_Stray()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/193-test", "193-test");

        var warnings = await WarningsAsync(repo);

        await Assert.That(warnings.Count).IsEqualTo(0);
    }

    private static async Task<IReadOnlyList<string>> WarningsAsync(TempGitRepo repo)
    {
        var git = new GitClient(repo.Root);
        var snapshot = await new WorktreeScanner(git, "main")
            .ReadAsync(repo.WorktreesRoot, includeSerena: false, CancellationToken.None);
        return await WorktreeWarnings.CollectAsync(git, "main", snapshot.Worktrees, CancellationToken.None);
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
        repo.Write("shared.txt", "base\n");
        repo.Commit("init");
        return repo;
    }
}
