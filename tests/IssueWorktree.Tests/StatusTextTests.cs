using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

public sealed class StatusTextTests
{
    [Test]
    public async Task Text_Report_Contains_Every_Tree_From_Report()
    {
        var text = StatusText.Render(Report());

        await Assert.That(text).Contains("[default] dev");
        await Assert.That(text).Contains("[in-work] issue/235-tools-silent-output");
        await Assert.That(text).Contains(@"path: D:\repo worktrees\235-tools-silent-output");
        await Assert.That(text).Contains("ahead: 2  behind: 0  changes: 1");
        await Assert.That(text).Contains("summary: total 1, can-close 0, in-work 1");
        await Assert.That(text).Contains("  warning: the tree of task 181 is behind");
        await Assert.That(text).Contains("  orphan: port 9125, pid 42");
    }

    [Test]
    public async Task Text_Report_Without_Trees_Is_Not_Empty()
    {
        var report = Report() with { Worktrees = [], Warnings = [] };

        var text = StatusText.Render(report);

        await Assert.That(text).Contains("worktree status (base: dev)");
        await Assert.That(text).Contains("summary: total 0");
    }

    [Test]
    public async Task Task_Report_Shows_Tree_Issue_File_And_Hint()
    {
        var report = Report();
        var task = new TaskStatusReport(
            "235",
            report.Worktrees[1],
            "Issues/In Progress/235. Infra - tools silently print nothing.md",
            null,
            "the tree is behind - merge the base");

        var text = StatusText.RenderTask(task, "dev");

        await Assert.That(text).Contains("worktree status 235 (base: dev)");
        await Assert.That(text).Contains("[in-work] issue/235-tools-silent-output");
        await Assert.That(text).Contains("issue: Issues/In Progress/235. Infra - tools silently print nothing.md");
        await Assert.That(text).Contains("note: the tree is behind - merge the base");
    }

    private static WorktreeStatusReport Report()
    {
        var defaultTree = new WorktreeEntry(
            @"D:\repo",
            "dev",
            "abc",
            IsDefault: true,
            IsForeign: false,
            Detached: false,
            Locked: false,
            Missing: false,
            Ahead: null,
            Behind: null,
            Changes: 0,
            ChangeFiles: [],
            LastCommitDate: "2026-11-17",
            LastCommitSubject: "235: task created",
            IssueNumber: null,
            TempFiles: 10,
            TempBytes: 1024,
            Serena: null,
            WorktreeState.Default);

        var taskTree = new WorktreeEntry(
            @"D:\repo worktrees\235-tools-silent-output",
            "issue/235-tools-silent-output",
            "def",
            IsDefault: false,
            IsForeign: false,
            Detached: false,
            Locked: false,
            Missing: false,
            Ahead: 2,
            Behind: 0,
            Changes: 1,
            ChangeFiles: [" M src/IssueWorktree/Features/Status/StatusText.cs"],
            LastCommitDate: "2026-11-17",
            LastCommitSubject: "235: task taken into work",
            IssueNumber: 235,
            TempFiles: 3,
            TempBytes: 2048,
            Serena: new SerenaInstance(9126, 77, 50, true, @"D:\repo worktrees\235-tools-silent-output"),
            WorktreeState.InWork);

        return new WorktreeStatusReport(
            @"D:\repo",
            "dev",
            @"D:\repo worktrees",
            @"D:\repo",
            [defaultTree, taskTree],
            [new SerenaInstance(9122, 1, 80, true, @"D:\repo"), new SerenaInstance(9126, 77, 50, true, @"D:\repo worktrees\235-tools-silent-output")],
            [new SerenaInstance(9125, 42, 30, true, @"D:\repo worktrees\186-dead")],
            SerenaAvailable: true,
            SerenaError: null,
            Warnings: ["the tree of task 181 is behind dev by 7 commit(s) - merge the base"]);
    }
}
