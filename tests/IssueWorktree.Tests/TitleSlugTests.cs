using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Start;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class TitleSlugTests
{
    [Test]
    public async Task Transliterates_Cyrillic()
    {
        await Assert.That(TitleSlug.Slugify("инструмент работы с worktree"))
            .IsEqualTo("instrument-raboty-s-worktree");
    }

    [Test]
    public async Task Strips_Number_And_Category()
    {
        await Assert.That(TitleSlug.FromTitle("# 188. Feat — инструмент работы с worktree"))
            .IsEqualTo("instrument-raboty-s-worktree");
        await Assert.That(TitleSlug.FromTitle("Bug — prune прокси без конфига Serena"))
            .IsEqualTo("prune-proksi-bez-konfiga-serena");
    }

    [Test]
    public async Task Handles_Punctuation_And_Empty_Title()
    {
        await Assert.That(TitleSlug.Slugify("start, sync; status!")).IsEqualTo("start-sync-status");
        await Assert.That(TitleSlug.Slugify("!!!")).IsEqualTo("task");
    }

    [Test]
    public async Task Truncates_To_Forty_Characters_Without_Trailing_Hyphen()
    {
        var slug = TitleSlug.Slugify("очень длинное название задачи с множеством слов и подробностей");

        await Assert.That(slug.Length <= 40).IsTrue();
        await Assert.That(slug.EndsWith('-')).IsFalse();
        await Assert.That(slug.StartsWith("ochen-dlinn")).IsTrue();
    }
}