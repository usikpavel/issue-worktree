using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Build;

namespace IssueWorktree.Tests;

public sealed class TreeBuilderTests
{
    [Test]
    public async Task Exit_zero_is_ok()
    {
        var report = TreeBuilder.Classify(0, "", "");

        await Assert.That(report.Status).IsEqualTo(BuildStatus.Ok);
        await Assert.That(report.Errors).IsEmpty();
    }

    [Test]
    public async Task Only_MSB4803_errors_are_partial_com()
    {
        const string output = """
            C:\src\ComProject.csproj(1,1): error MSB4803: The task "ResolveComReference" is not supported on the .NET Core version of MSBuild.
            """;

        var report = TreeBuilder.Classify(1, output, "");

        await Assert.That(report.Status).IsEqualTo(BuildStatus.PartialCom);
        await Assert.That(BuildStatusText.ToText(report.Status)).IsEqualTo("partial-com");
    }

    [Test]
    public async Task Other_errors_are_failed()
    {
        const string output = """
            C:\src\App.csproj(10,5): error CS1002: ; expected
            C:\src\ComProject.csproj(1,1): error MSB4803: The task "ResolveComReference" is not supported.
            """;

        var report = TreeBuilder.Classify(1, output, "");

        await Assert.That(report.Status).IsEqualTo(BuildStatus.Failed);
        await Assert.That(report.ExitCode).IsEqualTo(1);
        await Assert.That(report.Errors.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Failed_without_error_lines_keeps_the_tail()
    {
        var report = TreeBuilder.Classify(2, "line 1\nline 2", "stderr line");

        await Assert.That(report.Status).IsEqualTo(BuildStatus.Failed);
        await Assert.That(report.Errors.Count > 0).IsTrue();
    }

    [Test]
    public async Task Language_without_build_is_not_needed_and_has_no_warning()
    {
        var plan = new LanguagePlan(LanguageDetector.Python, NeedsBuild: false, BuildCommand: null, ".", ".");

        var report = await new TreeBuilder().BuildAsync(plan, noBuild: false, CancellationToken.None);

        await Assert.That(report.Status).IsEqualTo(BuildStatus.NotNeeded);
        await Assert.That(BuildStatusText.ToText(report.Status)).IsEqualTo("not-needed");
        await Assert.That(TreeBuilder.Warnings(report)).IsEmpty();
    }

    [Test]
    public async Task Build_language_without_command_is_skipped_with_warning()
    {
        var plan = new LanguagePlan(LanguageDetector.Dotnet, NeedsBuild: true, BuildCommand: null, ".", ".");

        var report = await new TreeBuilder().BuildAsync(plan, noBuild: false, CancellationToken.None);
        var warnings = TreeBuilder.Warnings(report);

        await Assert.That(report.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(BuildStatusText.ToText(report.Status)).IsEqualTo("skipped");
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0]).Contains("Serena");
    }

    [Test]
    public async Task No_build_flag_skips_and_warns()
    {
        var plan = new LanguagePlan(LanguageDetector.Dotnet, NeedsBuild: true, BuildCommand: "echo build", ".", ".");

        var report = await new TreeBuilder().BuildAsync(plan, noBuild: true, CancellationToken.None);

        await Assert.That(report.Status).IsEqualTo(BuildStatus.Skipped);
        await Assert.That(TreeBuilder.Warnings(report).Count).IsEqualTo(1);
    }
}
