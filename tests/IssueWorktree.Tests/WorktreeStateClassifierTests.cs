using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class WorktreeStateClassifierTests
{
    [Test]
    public async Task Default_Tree_Is_Never_A_Candidate()
    {
        await Assert.That(Classify(isDefault: true, ahead: 0, changes: 0)).IsEqualTo(WorktreeState.Default);
        await Assert.That(Classify(isDefault: true, ahead: 5, changes: 3)).IsEqualTo(WorktreeState.Default);
    }

    [Test]
    public async Task Foreign_And_Missing_Override_Work_State()
    {
        await Assert.That(Classify(isForeign: true, ahead: 2)).IsEqualTo(WorktreeState.Foreign);
        await Assert.That(Classify(missing: true, ahead: 2)).IsEqualTo(WorktreeState.Missing);
    }

    [Test]
    public async Task Own_Commits_Mean_In_Work()
    {
        await Assert.That(Classify(ahead: 1)).IsEqualTo(WorktreeState.InWork);
    }

    [Test]
    public async Task Merged_With_Changes_Is_Merged_Dirty()
    {
        await Assert.That(Classify(ahead: 0, changes: 1)).IsEqualTo(WorktreeState.MergedDirty);
    }

    [Test]
    public async Task Merged_And_Clean_Can_Close()
    {
        await Assert.That(Classify(ahead: 0, changes: 0)).IsEqualTo(WorktreeState.CanClose);
    }

    [Test]
    public async Task Detached_And_Locked_Are_Reported()
    {
        await Assert.That(Classify(detached: true, ahead: 0)).IsEqualTo(WorktreeState.Detached);
        await Assert.That(Classify(locked: true, ahead: 0)).IsEqualTo(WorktreeState.Locked);
    }

    [Test]
    public async Task State_Text_Is_Stable_For_Json_And_Output()
    {
        await Assert.That(WorktreeStateClassifier.ToText(WorktreeState.CanClose)).IsEqualTo("can-close");
        await Assert.That(WorktreeStateClassifier.ToText(WorktreeState.InWork)).IsEqualTo("in-work");
        await Assert.That(WorktreeStateClassifier.ToText(WorktreeState.MergedDirty)).IsEqualTo("merged-dirty");
    }

    private static WorktreeState Classify(
        bool isDefault = false,
        bool isForeign = false,
        bool missing = false,
        bool detached = false,
        bool locked = false,
        int? ahead = 0,
        int changes = 0)
        => WorktreeStateClassifier.Classify(isDefault, isForeign, missing, detached, locked, ahead, changes);
}
