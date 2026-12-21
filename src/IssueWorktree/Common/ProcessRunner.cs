using System.Diagnostics;
using System.Text;

namespace IssueWorktree.Common;

/// <summary>Result of an external process: exit code and both streams.</summary>
public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);

/// <summary>
/// Runs an external process: a path with a space goes as one argument, no command-line gluing.
/// Both streams are read in parallel to avoid deadlocks. The string overload is for a shell that
/// parses the command line itself (`cmd.exe` on Windows, `/bin/sh` on Unix).
/// </summary>
public static class ProcessRunner
{
    public static Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = CreateStartInfo(fileName, workingDirectory);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return RunProcessAsync(fileName, startInfo, cancellationToken);
    }

    /// <summary>Runs with a ready command line for a shell that parses it itself.</summary>
    public static Task<ProcessResult> RunAsync(
        string fileName,
        string arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = CreateStartInfo(fileName, workingDirectory);
        startInfo.Arguments = arguments;
        return RunProcessAsync(fileName, startInfo, cancellationToken);
    }

    /// <summary>
    /// Runs a shell command line: `cmd.exe /d /s /c` on Windows, `/bin/sh -c` on Unix. The command
    /// line is passed as one argument to the shell (through `ArgumentList`), so quoting stays intact.
    /// </summary>
    public static Task<ProcessResult> RunShellAsync(
        string commandLine,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            return RunAsync("cmd.exe", $"/d /s /c \"{commandLine}\"", workingDirectory, cancellationToken);
        }

        return RunAsync("/bin/sh", ["-c", commandLine], workingDirectory, cancellationToken);
    }

    private static ProcessStartInfo CreateStartInfo(string fileName, string workingDirectory)
        => new(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

    private static async Task<ProcessResult> RunProcessAsync(
        string fileName,
        ProcessStartInfo startInfo,
        CancellationToken cancellationToken)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"could not start {fileName}");

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        return new ProcessResult(process.ExitCode, await stdout, await stderr);
    }
}
