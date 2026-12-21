using System.Text.RegularExpressions;
using IssueWorktree.Common;

namespace IssueWorktree.Features.Build;

/// <summary>
/// Builds the task tree before the first Serena call: an instance started before the build keeps a
/// broken model and reports false missing-type errors. COM projects do not build from the console
/// (MSB4803) - that is an expected state, not a failure.
/// </summary>
public sealed class TreeBuilder
{
    public const string SkippedWarning = "the tree is not built - Serena may report false errors";

    private static readonly Regex ErrorLine = new(@":\s*error\s+[A-Z]+\d{3,}", RegexOptions.Compiled);

    public async Task<BuildReport> BuildAsync(
        LanguagePlan plan,
        bool noBuild,
        CancellationToken cancellationToken)
    {
        if (!plan.NeedsBuild)
            return new BuildReport(BuildStatus.NotNeeded, -1, []);

        if (noBuild || string.IsNullOrWhiteSpace(plan.BuildCommand))
            return new BuildReport(BuildStatus.Skipped, -1, []);

        var result = await ProcessRunner.RunShellAsync(
            plan.BuildCommand!, plan.WorkingDirectory, cancellationToken);
        return Classify(result.ExitCode, result.StdOut, result.StdErr);
    }

    /// <summary>Build status from the exit code and the output: the only failure allowed is MSB4803.</summary>
    public static BuildReport Classify(int exitCode, string stdout, string stderr)
    {
        var lines = (stdout + "\n" + stderr)
            .Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .ToList();

        if (exitCode == 0)
            return new BuildReport(BuildStatus.Ok, 0, []);

        var errors = lines
            .Where(line => ErrorLine.IsMatch(line))
            .Distinct(StringComparer.Ordinal)
            .Take(40)
            .ToList();

        var partialCom = errors.Count > 0
                         && errors.All(line => line.Contains("MSB4803", StringComparison.Ordinal));

        return new BuildReport(
            partialCom ? BuildStatus.PartialCom : BuildStatus.Failed,
            exitCode,
            errors.Count > 0 ? errors : lines.TakeLast(10).ToList());
    }

    /// <summary>Warnings for the output: a skipped build means Serena may show false errors.</summary>
    public static IReadOnlyList<string> Warnings(BuildReport report)
        => report.Status == BuildStatus.Skipped ? [SkippedWarning] : [];
}
