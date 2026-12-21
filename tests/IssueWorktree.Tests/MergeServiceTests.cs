using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Merge;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class MergeServiceTests
{
    [Test]
    public async Task Merges_Clean_Worktree_With_NoFf()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);

        var result = await Service(repo).MergeAsync(
            "194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None);

        await Assert.That(result.AlreadyMerged).IsFalse();
        await Assert.That(result.Ahead).IsEqualTo(1);
        await Assert.That(result.MergeCommit.Length > 0).IsTrue();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "feature.txt"))).IsTrue();
        await Assert.That(repo.Git("log", "--merges", "-1", "--pretty=%s")).Contains("issue/194-test");
        repo.Git("merge-base", "--is-ancestor", "issue/194-test", "main");
    }

    [Test]
    public async Task Already_Merged_When_No_Own_Commits()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/194-test", "194-test");

        var result = await Service(repo).MergeAsync(
            "194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None);

        await Assert.That(result.AlreadyMerged).IsTrue();
        await Assert.That(result.DryRun).IsFalse();
        await Assert.That(result.MergeCommit).IsEmpty();
    }

    [Test]
    public async Task Already_Merged_When_Branch_Is_Behind_Base()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/194-test", "194-test");
        repo.Write("main.txt", "main move\n");
        repo.Commit("main move");

        var result = await Service(repo).MergeAsync(
            "194", allowBehind: false, showAllowBehindHint: false, dryRun: false, CancellationToken.None);

        await Assert.That(result.AlreadyMerged).IsTrue();
        await Assert.That(result.Ahead).IsEqualTo(0);
        await Assert.That(result.Behind).IsEqualTo(1);
    }

    [Test]
    public async Task Behind_Hint_Shows_Allow_Behind_Only_For_Merge()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);
        repo.Write("main.txt", "main move\n");
        repo.Commit("main move");

        var accept = await CatchAsync(() => Service(repo).MergeAsync(
            "194", allowBehind: false, showAllowBehindHint: false, dryRun: false, CancellationToken.None));
        var merge = await CatchAsync(() => Service(repo).MergeAsync(
            "194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));

        await Assert.That(accept).IsNotNull();
        await Assert.That(accept!.Message.Contains("--allow-behind")).IsFalse();
        await Assert.That(merge).IsNotNull();
        await Assert.That(merge!.Message.Contains("--allow-behind")).IsTrue();
    }

    [Test]
    public async Task Refuses_Dirty_Default_Tree()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/194-test", "194-test");
        File.WriteAllText(Path.Combine(repo.Root, "dirty.txt"), "dirty");

        var exception = await CatchAsync(() => Service(repo)
            .MergeAsync("194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Refuses_Dirty_Task_Worktree()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        File.WriteAllText(Path.Combine(worktreePath, "dirty.txt"), "dirty");

        var exception = await CatchAsync(() => Service(repo)
            .MergeAsync("194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Refuses_Behind_Without_Flag_And_Merges_With_It()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);

        repo.Write("main.txt", "main move\n");
        repo.Commit("main move");

        var exception = await CatchAsync(() => Service(repo)
            .MergeAsync("194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));
        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);

        var result = await Service(repo)
            .MergeAsync("194", allowBehind: true, showAllowBehindHint: true, dryRun: false, CancellationToken.None);
        await Assert.That(result.AlreadyMerged).IsFalse();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "feature.txt"))).IsTrue();
    }

    [Test]
    public async Task Dry_Run_Does_Not_Merge()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        CommitFeature(worktreePath);

        var result = await Service(repo)
            .MergeAsync("194", allowBehind: false, showAllowBehindHint: true, dryRun: true, CancellationToken.None);

        await Assert.That(result.DryRun).IsTrue();
        await Assert.That(result.Ahead).IsEqualTo(1);
        await Assert.That(result.MergeCommit).IsEmpty();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "feature.txt"))).IsFalse();
    }

    [Test]
    public async Task Refuses_When_Default_Tree_Is_Not_On_Base()
    {
        using var repo = CreateRepo();
        repo.CreateWorktree("issue/194-test", "194-test");
        repo.Git("checkout", "-b", "feature-base");

        var exception = await CatchAsync(() => Service(repo)
            .MergeAsync("194", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Refuses_When_Worktree_Holds_Another_Task_Branch()
    {
        using var repo = CreateRepo();
        var worktreePath = repo.CreateWorktree("issue/193-test", "193-test");
        repo.Git("-C", worktreePath, "switch", "-c", "issue/194-other");
        CommitFeature(worktreePath);

        var exception = await CatchAsync(() => Service(repo)
            .MergeAsync("193", allowBehind: false, showAllowBehindHint: true, dryRun: false, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(exception.Message).Contains("issue/194-other");
        await Assert.That(File.Exists(Path.Combine(repo.Root, "feature.txt"))).IsFalse();
    }

    [Test]
    public async Task Queue_Rename_In_Base_Does_Not_Move_Review_File_To_Done()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write("Issues/Review/old.md", "task file\n");
        repo.Commit("init");

        var worktreePath = repo.CreateWorktree("issue/194-test", "194-test");
        WriteAndCommit(worktreePath, "Issues/Review/new.md", "task file\n", "add review file");

        Directory.CreateDirectory(Path.Combine(repo.Root, "Issues", "Done"));
        repo.Git("mv", "Issues/Review/old.md", "Issues/Done/old.md");
        repo.Commit("move review to done");

        var result = await Service(repo).MergeAsync(
            "194", allowBehind: true, showAllowBehindHint: true, dryRun: false, CancellationToken.None);

        await Assert.That(result.AlreadyMerged).IsFalse();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Review", "new.md"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "new.md"))).IsFalse();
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

    private static MergeService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main");

    private static async Task<MergeException?> CatchAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (MergeException ex)
        {
            return ex;
        }
    }
}
