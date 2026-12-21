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
        repo.Write("Issues/Review/188. Feat - example.md", "# 188. Feat - example\n");
        repo.Commit("review");

        var result = await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("188"), CancellationToken.None);

        await Assert.That(result.Path).IsEqualTo("Issues/Done/188. Feat - example.md");
        await Assert.That(result.Commit).Contains("-> Done (#188)");
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "188. Feat - example.md"))).IsTrue();
        await Assert.That(repo.Git("status", "--porcelain").Trim()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Keeps_Subtask_Folder()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/Review/188/188.2. Sub.md", "# 188.2. Sub\n");
        repo.Commit("review");

        var result = await DoneMover.MoveAsync(
            repo.Root, new GitClient(repo.Root), IssueId.Parse("188.2"), CancellationToken.None);

        await Assert.That(result.Path).IsEqualTo("Issues/Done/188/188.2. Sub.md");
        await Assert.That(File.Exists(Path.Combine(repo.Root, "Issues", "Done", "188", "188.2. Sub.md"))).IsTrue();
    }

    [Test]
    public async Task Refuses_When_Review_Has_No_File()
    {
        using var repo = new TempGitRepo();
        repo.Write("Issues/In Progress/188. Feat - example.md", "# 188. Feat - example\n");
        repo.Commit("taken");

        var error = await Assert.That(() => DoneMover.MoveAsync(
                repo.Root, new GitClient(repo.Root), IssueId.Parse("188"), CancellationToken.None))
            .Throws<InvalidOperationException>();

        await Assert.That(error!.Message).Contains("Issues/Review");
    }
}