using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Start;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class StartServiceTests
{
    [Test]
    public async Task Creates_Worktree_Moves_Issue_And_Commits()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");

        var result = await Service(repo).StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(result.Created).IsTrue();
        await Assert.That(result.SlugAuto).IsTrue();
        await Assert.That(result.Id).IsEqualTo(46);
        await Assert.That(result.Branch).IsEqualTo("issue/46-test-task");
        await Assert.That(Directory.Exists(result.Path)).IsTrue();
        await Assert.That(File.Exists(Path.Combine(
                result.Path, "Issues", "In Progress", "46. Feat - test task.md")))
            .IsTrue();
        await Assert.That(repo.Git("-C", result.Path, "log", "-1", "--pretty=%s"))
            .Contains("46: task taken into work (#46)");
    }

    [Test]
    public async Task Removes_Empty_Task_Folder_After_Starting_Last_Subtask()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");
        var service = Service(repo);
        var parent = await service.StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);
        var subtaskPath = Path.Combine(parent.Path, "Issues", "Backlog", "46", "46.1. Sub.md");
        Directory.CreateDirectory(Path.GetDirectoryName(subtaskPath)!);
        await File.WriteAllTextAsync(subtaskPath, "# 46.1. Sub\n");
        repo.Git("-C", parent.Path, "add", "-A");
        repo.Git("-C", parent.Path, "commit", "-m", "subtask");

        await service.StartAsync("46.1", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(File.Exists(Path.Combine(
                parent.Path, "Issues", "In Progress", "46", "46.1. Sub.md")))
            .IsTrue();
        await Assert.That(Directory.Exists(Path.Combine(parent.Path, "Issues", "Backlog", "46"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(parent.Path, "Issues", "Backlog"))).IsTrue();
    }

    [Test]
    public async Task Rewrites_Relative_Links_In_Moved_Issue()
    {
        using var repo = CreateRepo(
            "Issues/Backlog/46. Feat - test task.md",
            "# 46. Feat - test task\n\nLink to [47](<47. Feat - neighbor.md>).\n");
        repo.Write("Issues/Backlog/47. Feat - neighbor.md", "# 47. Feat — neighbor\n");
        repo.Commit("neighbor");

        var result = await Service(repo).StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        var moved = Path.Combine(result.Path, "Issues", "In Progress", "46. Feat - test task.md");
        var text = await File.ReadAllTextAsync(moved);
        await Assert.That(text).Contains("<../Backlog/47. Feat - neighbor.md>");
        await Assert.That(text).DoesNotContain("<47. Feat - neighbor.md>");
    }

    [Test]
    public async Task Second_Start_Reuses_Worktree()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");
        var service = Service(repo);

        await service.StartAsync("46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);
        var again = await service.StartAsync("46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(again.Created).IsFalse();
        await Assert.That(again.Reused).IsTrue();

        var snapshot = await new WorktreeScanner(new GitClient(repo.Root), "main")
            .ReadAsync(repo.WorktreesRoot, includeSerena: false, CancellationToken.None);
        await Assert.That(snapshot.Worktrees.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Refuses_Task_In_Review()
    {
        using var repo = CreateRepo("Issues/Review/47. Feat - done.md", "# 47. Feat — done\n");

        var exception = await CatchAsync(() => Service(repo).StartAsync(
            "47", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Unknown_Task_Returns_Not_Found()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46\n");

        var exception = await CatchAsync(() => Service(repo).StartAsync(
            "999", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(3);
    }

    [Test]
    public async Task Subtask_Requires_Parent_Worktree()
    {
        using var repo = CreateRepo("Issues/Backlog/46/46.1. Sub.md", "# 46.1. Sub\n");

        var exception = await CatchAsync(() => Service(repo).StartAsync(
            "46.1", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
    }

    [Test]
    public async Task Start_Without_Committed_Issue_Does_Not_Create_Worktree()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Commit("init");
        repo.Write("Issues/Backlog/48. Feat - not committed.md", "# 48. Feat — not committed\n");

        var exception = await CatchAsync(() => Service(repo).StartAsync(
            "48", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(repo.Git("worktree", "list").Trim().Split('\n').Length).IsEqualTo(1);
        await Assert.That(repo.Git("branch", "--list", "issue/48-*").Trim()).IsEqualTo("");
    }

    [Test]
    public async Task Reused_Tree_Behind_Base_Says_Sync()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Commit("init");
        // The tree was created before the task file was committed.
        repo.CreateWorktree("issue/46-test-task", "46-test-task");
        repo.Write("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");
        repo.Commit("issue");

        var exception = await CatchAsync(() => Service(repo).StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Code).IsEqualTo(2);
        await Assert.That(exception.Message).Contains("sync 46");
    }

    [Test]
    public async Task Reused_Worktree_Reports_Behind()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");
        var service = Service(repo);
        await service.StartAsync("46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        repo.Write("README.md", "base change\n");
        repo.Commit("base change");

        var again = await service.StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(again.Behind).IsEqualTo((int?)1);
    }

    [Test]
    public async Task Uses_Explicit_Slug_And_Reports_It()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");

        var result = await Service(repo).StartAsync(
            "46", "issue-viewer", null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(result.SlugAuto).IsFalse();
        await Assert.That(result.Branch).IsEqualTo("issue/46-issue-viewer");
        await Assert.That(Path.GetFileName(result.Path)).IsEqualTo("46-issue-viewer");
    }

    [Test]
    public async Task Second_Start_Commits_Move_Left_By_Index_Lock()
    {
        using var repo = CreateRepo("Issues/Backlog/46. Feat - test task.md", "# 46. Feat — test task\n");
        var worktreePath = repo.CreateWorktree("issue/46-test-task", "46-test-task");
        Directory.CreateDirectory(Path.Combine(worktreePath, "Issues", "In Progress"));

        // The state after a `start` failure on a foreign `index.lock`: the file is moved, not committed.
        await new GitClient(worktreePath).RunAsync(
            CancellationToken.None,
            "mv", "Issues/Backlog/46. Feat - test task.md", "Issues/In Progress/46. Feat - test task.md");

        var result = await Service(repo).StartAsync(
            "46", null, null, repo.WorktreesRoot, noBuild: true, CancellationToken.None);

        await Assert.That(result.Reused).IsTrue();
        await Assert.That(repo.Git("-C", worktreePath, "log", "-1", "--pretty=%s"))
            .Contains("46: task taken into work (#46)");
        await Assert.That(repo.Git("-C", worktreePath, "status", "--porcelain").Trim()).IsEqualTo("");
    }

    [Test]
    public async Task Commit_Retries_When_Index_Lock_Is_Taken()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Commit("init");
        repo.Write("staged.txt", "staged\n");
        repo.Git("add", "staged.txt");

        var lockPath = Path.Combine(repo.Root, ".git", "index.lock");
        await File.WriteAllTextAsync(lockPath, "");
        var release = Task.Run(async () =>
        {
            await Task.Delay(250);
            File.Delete(lockPath);
        });

        await StartService.CommitAsync(new GitClient(repo.Root), repo.Root, "retry commit", CancellationToken.None);
        await release;

        await Assert.That(repo.Git("log", "-1", "--pretty=%s").Trim()).IsEqualTo("retry commit");
    }

    [Test]
    public async Task Commit_Reports_Index_Lock_After_Attempts()
    {
        using var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Commit("init");
        repo.Write("staged.txt", "staged\n");
        repo.Git("add", "staged.txt");

        var lockPath = Path.Combine(repo.Root, ".git", "index.lock");
        await File.WriteAllTextAsync(lockPath, "");

        var exception = await CatchAsync(() =>
            StartService.CommitAsync(new GitClient(repo.Root), repo.Root, "retry commit", CancellationToken.None));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Message).Contains("index.lock");
        File.Delete(lockPath);
    }

    private static TempGitRepo CreateRepo(string issuePath, string content)
    {
        var repo = new TempGitRepo();
        repo.Write("AGENTS.md", "# test\n");
        repo.Write(issuePath, content);
        repo.Commit("init");
        return repo;
    }

    private static StartService Service(TempGitRepo repo) => new(new GitClient(repo.Root), "main");

    private static async Task<StartException?> CatchAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (StartException ex)
        {
            return ex;
        }
    }
}
