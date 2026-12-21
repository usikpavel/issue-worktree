using Microsoft.Extensions.Logging;

namespace IssueWorktree.Common;

/// <summary>A git failure: the command returned a non-zero exit code.</summary>
public sealed class GitException(string message) : Exception(message);

/// <summary>
/// Runs git in a given directory. Long paths and non-ASCII file names are enabled for every call:
/// a worktree lives in a long path, and `status --porcelain` escapes non-ASCII otherwise.
/// </summary>
public sealed class GitClient(string workingDirectory, ILogger? logger = null)
{
    public string WorkingDirectory { get; } = workingDirectory;

    public async Task<string> RunAsync(CancellationToken cancellationToken, params string[] arguments)
    {
        var result = await RunRawAsync(cancellationToken, arguments);
        if (result.ExitCode != 0)
        {
            throw new GitException(
                $"git {string.Join(' ', arguments)} exited with code {result.ExitCode}: {result.StdErr.Trim()}");
        }

        return result.StdOut;
    }

    public Task<ProcessResult> TryRunAsync(CancellationToken cancellationToken, params string[] arguments)
        => RunRawAsync(cancellationToken, arguments);

    private async Task<ProcessResult> RunRawAsync(CancellationToken cancellationToken, string[] arguments)
    {
        var full = new List<string> { "-c", "core.longpaths=true", "-c", "core.quotepath=false" };
        full.AddRange(arguments);

        logger?.LogDebug("git {Arguments} (cwd {Directory})", string.Join(' ', full), WorkingDirectory);
        var result = await ProcessRunner.RunAsync("git", full, WorkingDirectory, cancellationToken);
        logger?.LogDebug("git exit {ExitCode}: {StdErr}", result.ExitCode, result.StdErr.Trim());

        return result;
    }
}
