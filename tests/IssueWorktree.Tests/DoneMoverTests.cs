using Issues.Core.Features.Locate;
using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;
using IssueWorktree.Features.Accept;

namespace IssueWorktree.Tests;

/// <summary>`accept --done`: the task file moves from `Review` to `Done` after the merge.</summary>
[NotInParallel]
public sealed class DoneMoverTests
{
    [Test]
    public async Task Moves_Review_File_To_Done_And_Commits()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/Review/42. Feat - example.md", "# 42. Feat - example\n");
        repo.Commit("review");

        var result = await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("42"), CancellationToken.None);

        await Assert.That(result.Path).IsEqualTo("Issues/Done/42. Feat - example.md");
        await Assert.That(result.Commit).Contains("-> Done (#42)");
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "42. Feat - example.md"))).IsTrue();
        await Assert.That(repo.Git("status", "--porcelain").Trim()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Retries_When_Task_File_Is_Locked()
    {
        if (!OperatingSystem.IsWindows())
        {
            // Renaming an open file fails only on Windows: on Unix the file stays accessible by path.
            return;
        }

        using var repo = new TempGitRepo();
        const string relative = "Issues/Review/42. Feat - example.md";
        repo.Write(relative, "# 42. Feat - example\n");
        repo.Commit("review");
        var path = Path.Combine(repo.Root, relative.Replace('/', Path.DirectorySeparatorChar));
        var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var release = Task.Run(async () =>
        {
            await Task.Delay(250);
            hold.Dispose();
        });

        try
        {
            var result = await DoneMover.MoveAsync(
                repo.Root, new GitClient(repo.Root), IssueId.Parse("42"), CancellationToken.None);

            await Assert.That(result.Path).IsEqualTo("Issues/Done/42. Feat - example.md");
            await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "42. Feat - example.md"))).IsTrue();
        }
        finally
        {
            await release;
        }
    }

    [Test]
    public async Task Reports_Locked_File_After_Attempts()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var repo = new TempGitRepo();
        const string relative = "Issues/Review/42. Feat - example.md";
        repo.Write(relative, "# 42. Feat - example\n");
        repo.Commit("review");
        var path = Path.Combine(repo.Root, relative.Replace('/', Path.DirectorySeparatorChar));
        using var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        GitException? error = null;
        try
        {
            await DoneMover.MoveAsync(
                repo.Root, new GitClient(repo.Root), IssueId.Parse("42"), CancellationToken.None);
        }
        catch (GitException exception)
        {
            error = exception;
        }

        await Assert.That(error).IsNotNull();
        await Assert.That(error!.Message).Contains("Permission denied");
        await Assert.That(error.Message).Contains("attempts");
    }

    [Test]
    public async Task Failure_Message_Names_Manual_Move_Command()
    {
        var message = AcceptCommand.DoneMoveFailure("42", new GitException("mv failed"));

        await Assert.That(message).Contains("issues move 42 --tree default --to Done");
        await Assert.That(message).Contains("mv failed");
    }

    [Test]
    public async Task Keeps_Subtask_Folder()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/Review/42/42.2. Sub.md", "# 42.2. Sub\n");
        repo.Commit("review");

        var result = await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("42.2"), CancellationToken.None);

        await Assert.That(result.Path).IsEqualTo("Issues/Done/42/42.2. Sub.md");
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "42", "42.2. Sub.md"))).IsTrue();
    }

    [Test]
    public async Task Removes_Empty_Task_Folder_After_Moving_Last_Subtask()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/Review/42/42.2. Sub.md", "# 42.2. Sub\n");
        repo.Commit("review");

        await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("42.2"), CancellationToken.None);

        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "42", "42.2. Sub.md"))).IsTrue();
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review", "42"))).IsFalse();
        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review"))).IsTrue();
        await Assert.That(repo.Git("status", "--porcelain").Trim()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Keeps_Task_Folder_With_Another_File()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/Review/42/42.2. Sub.md", "# 42.2. Sub\n");
        repo.Write("Issues/Review/42/notes.txt", "notes\n");
        repo.Commit("review");

        await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("42.2"), CancellationToken.None);

        await Assert.That(Directory.Exists(Path.Combine(repo.Root, "Issues", "Review", "42"))).IsTrue();
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Review", "42", "notes.txt"))).IsTrue();
    }

    [Test]
    public async Task Refuses_When_Review_Has_No_File()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/In Progress/42. Feat - example.md", "# 42. Feat - example\n");
        repo.Commit("taken");

        var error = await Assert.That(() => DoneMover.MoveAsync(
                repo.Root, new GitClient(repo.Root), IssueId.Parse("42"), CancellationToken.None))
            .Throws<InvalidOperationException>();

        await Assert.That(error!.Message).Contains("Issues/Review");
    }
}