using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class WorktreeListParserTests
{
    [Test]
    public async Task Parses_Default_And_Linked_Worktrees()
    {
        const string porcelain = """
            worktree D:/Dev/test-project
            HEAD 1111111
            branch refs/heads/dev

            worktree D:/Dev/test-project worktrees/188-tool
            HEAD 2222222
            branch refs/heads/issue/188-tool

            """;

        var entries = WorktreeListParser.Parse(porcelain);

        await Assert.That(entries.Count).IsEqualTo(2);
        await Assert.That(entries[0].Path).IsEqualTo("D:/Dev/test-project");
        await Assert.That(entries[0].Branch).IsEqualTo("dev");
        await Assert.That(entries[1].Path).IsEqualTo("D:/Dev/test-project worktrees/188-tool");
        await Assert.That(entries[1].Branch).IsEqualTo("issue/188-tool");
    }

    [Test]
    public async Task Parses_Detached_Locked_And_Prunable()
    {
        const string porcelain = """
            worktree D:/Dev/a b
            HEAD 1111111
            detached
            locked maintenance

            worktree D:/Dev/c
            HEAD 2222222
            branch refs/heads/x
            prunable gitdir file points to non-existent location

            """;

        var entries = WorktreeListParser.Parse(porcelain);

        await Assert.That(entries.Count).IsEqualTo(2);
        await Assert.That(entries[0].Detached).IsTrue();
        await Assert.That(entries[0].LockedReason).IsEqualTo("maintenance");
        await Assert.That(entries[1].PrunableReason).IsEqualTo("gitdir file points to non-existent location");
    }

    [Test]
    public async Task Handles_Crlf()
    {
        const string porcelain = "worktree D:/Dev/test-project\r\nHEAD 1111111\r\nbranch refs/heads/dev\r\n\r\n";

        var entries = WorktreeListParser.Parse(porcelain);

        await Assert.That(entries.Count).IsEqualTo(1);
        await Assert.That(entries[0].Path).IsEqualTo("D:/Dev/test-project");
        await Assert.That(entries[0].Branch).IsEqualTo("dev");
    }

    [Test]
    public async Task Ignores_Empty_Input()
    {
        var entries = WorktreeListParser.Parse("");

        await Assert.That(entries).IsEmpty();
    }
}
