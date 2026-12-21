using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Sync;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class SyncServiceTests
{
    [Test]
    public async Task Merges_Base_Into_Worktree()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");

        repo.Write("shared.txt", "main moved\n");
        repo.Commit("main move");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: true, CancellationToken.None);

        await Assert.That(result.Merged).IsTrue();
        await Assert.That(result.AlreadyUpToDate).IsFalse();
        await Assert.That(result.Behind).IsEqualTo(0);
        await Assert.That(File.ReadAllText(Path.Combine(worktreePath, "shared.txt")))
            .IsEqualTo("main moved\n");
    }

    [Test]
    public async Task Already_Up_To_Date()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/194-test", "194-test");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: true, CancellationToken.None);

        await Assert.That(result.AlreadyUpToDate).IsTrue();
        await Assert.That(result.Merged).IsFalse();
        await Assert.That(result.Behind).IsEqualTo(0);
    }

    [Test]
    public async Task Refuses_Dirty_Worktree()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        File.WriteAllText(Path.Combine(worktreePath, "dirty.txt"), "dirty");

        var exception = await CatchAsync(() => Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Conflict_Leaves_Merge_And_Abort_Restores()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        var shared = Path.Combine(worktreePath, "shared.txt");

        File.WriteAllText(shared, "branch moved\n");
        repo.Git("-C", worktreePath, "commit", "-am", "branch move");
        repo.Write("shared.txt", "main moved\n");
        repo.Commit("main move");

        var exception = await CatchAsync(() => Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(repo.TryGit("-C", worktreePath, "rev-parse", "-q", "--verify", "MERGE_HEAD").ExitCode)
            .IsEqualTo(0);

        var aborted = await Service(repo).SyncAsync(
            "194", null, abort: true, noBuild: true, CancellationToken.None);

        await Assert.That(aborted.Aborted).IsTrue();
        await Assert.That(repo.TryGit("-C", worktreePath, "rev-parse", "-q", "--verify", "MERGE_HEAD").ExitCode)
            .IsNotEqualTo(0);
        await Assert.That(File.ReadAllText(shared)).IsEqualTo("branch moved\n");
        await Assert.That(repo.Git("-C", worktreePath, "status", "--porcelain").Trim()).IsEmpty();
    }

    [Test]
    public async Task Refuses_Default_Tree()
    {
        using var repo = CreateRepo();

        var exception = await CatchAsync(() => Service(repo).SyncAsync(
            null, repo.Root, abort: false, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Refuses_When_Worktree_Holds_Another_Task_Branch()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/193-test", "193-test");
        repo.Git("-C", worktreePath, "switch", "-c", "issue/194-other");

        var exception = await CatchAsync(() => Service(repo).SyncAsync(
            "193", null, abort: false, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(exception.Message).Contains("issue/194-other");
    }

    [Test]
    public async Task Queue_Rename_In_Base_Does_Not_Move_Review_File_To_Done()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write("Issues/Review/old.md", "task file\n");
        repo.Commit("init");

        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");

        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Done"));
        repo.Git("mv", "Issues/Review/old.md", "Issues/Done/old.md");
        repo.Commit("move review to done");

        WriteAndCommit(worktreePath, "Issues/Review/new.md", "task file\n", "add review file");

        var result = await Service(repo).SyncAsync(
            "194", null, abort: false, noBuild: true, CancellationToken.None);

        await Assert.That(result.Merged).IsTrue();
        await Assert.That(File.Exists(Path.Combine(worktreePath, "Issues", "Review", "new.md"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(worktreePath, "Issues", "Done", "new.md"))).IsFalse();
        await Assert.That(repo.Git("-C", worktreePath, "status", "--porcelain").Trim()).IsEmpty();
    }

    private static void WriteAndCommit(
        string worktreePath,
        string relativePath,
        string content,
        string message)
    {
        var path = Path.Combine(worktreePath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        var git = new GitClient(worktreePath);
        git.RunAsync(CancellationToken.None, "add", "-A").GetAwaiter().GetResult();
        git.RunAsync(CancellationToken.None, "commit", "-m", message).GetAwaiter().GetResult();
    }

    private static TempGitRepo CreateRepo()
    {
        var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write("shared.txt", "base\n");
        repo.Commit("init");
        return repo;
    }

    private static SyncService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main");

    private static async Task<SyncException?> CatchAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (SyncException ex)
        {
            return ex;
        }
    }
}
