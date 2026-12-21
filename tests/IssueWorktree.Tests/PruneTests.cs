using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Prune;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class PruneTests
{
    [Test]
    public async Task Removes_Registration_Of_Deleted_Worktree()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Commit("init");
        var worktreePath = repo.CreateWorktree("issue/191-test", "191-test");

        Directory.Delete(worktreePath, recursive: true);

        var pruner = new WorktreePruner(new GitClient(repo.Root), "main");
        var candidates = await pruner.FindMissingAsync(repo.WorktreesRoot, CancellationToken.None);

        await Assert.That(candidates.Count).IsEqualTo(1);
        await Assert.That(candidates[0].Path).IsEqualTo(Path.GetFullPath(worktreePath));
        await Assert.That(candidates[0].State).IsEqualTo(WorktreeState.Missing);

        await pruner.PruneAsync(dryRun: true, CancellationToken.None);
        await Assert.That(await CountWorktreesAsync(repo)).IsEqualTo(2);

        await pruner.PruneAsync(dryRun: false, CancellationToken.None);
        await Assert.That(await CountWorktreesAsync(repo)).IsEqualTo(1);
    }

    private static async Task<int> CountWorktreesAsync(TempGitRepo repo)
    {
        var snapshot = await new WorktreeScanner(new GitClient(repo.Root), "main")
            .ReadAsync(repo.WorktreesRoot, includeSerena: false, CancellationToken.None);
        return snapshot.Worktrees.Count;
    }
}
