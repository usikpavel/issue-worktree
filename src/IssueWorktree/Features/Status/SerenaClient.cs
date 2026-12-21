using System.ComponentModel;
using System.Text.Json;
using IssueWorktree.Common.Text;
using IssueWorktree.Common;

namespace IssueWorktree.Features.Status;

/// <summary>Answer about live Serena instances.</summary>
public sealed record SerenaStatus(bool Available, IReadOnlyList<SerenaInstance> Instances, string? Error);

/// <summary>Result of a proxy CLI call: availability, exit code and streams.</summary>
public sealed record SerenaRun(bool Available, int ExitCode, string StdOut, string StdErr, string? Error);

/// <summary>
/// Calls the Serena proxy CLI (`status --json`, `prune`, `stop`). The proxy is the
/// `serena-mcp-proxy` command on PATH (a global .NET tool), or a launcher path passed to the
/// constructor. A `.cmd`/`.bat` launcher runs through `cmd.exe` on Windows only; on other systems
/// it is reported as unavailable with a clear reason.
/// </summary>
public sealed class SerenaClient(string proxyLauncher)
{
    public const string DefaultCommand = "serena-mcp-proxy";

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Client for the `serena-mcp-proxy` command found on PATH.</summary>
    public static SerenaClient Default() => new(DefaultCommand);

    public async Task<SerenaStatus> ReadAsync(CancellationToken cancellationToken)
    {
        var run = await RunAsync(["status", "--json"], cancellationToken);
        if (!run.Available)
        {
            return new SerenaStatus(false, [], run.Error);
        }

        if (run.ExitCode != 0)
        {
            return new SerenaStatus(
                false,
                [],
                $"serena-mcp-proxy status: exit code {run.ExitCode}: {run.StdErr.Trim()}");
        }

        var text = JsonPayload.Extract(run.StdOut);
        if (text is null)
        {
            return new SerenaStatus(false, [], "serena-mcp-proxy status returned no JSON");
        }

        try
        {
            var instances = JsonSerializer.Deserialize<List<SerenaInstance>>(text, Options) ?? [];
            return new SerenaStatus(true, instances, null);
        }
        catch (JsonException ex)
        {
            return new SerenaStatus(false, [], $"could not parse `serena-mcp-proxy status --json`: {ex.Message}");
        }
    }

    /// <summary>
    /// Runs a proxy command. A Windows command script (`.cmd`/`.bat`) is passed to `cmd.exe` as one
    /// quoted line: its second parse loses quotes around a path with a space otherwise. Any other
    /// launcher (an executable or a bare command name) runs directly with an argument list.
    /// </summary>
    public async Task<SerenaRun> RunAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (LooksLikePath(proxyLauncher) && !File.Exists(proxyLauncher))
        {
            return new SerenaRun(false, -1, "", "", $"not found: {proxyLauncher}");
        }

        var directory = Path.GetDirectoryName(proxyLauncher);
        var workingDirectory = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : directory;

        if (IsCommandScript(proxyLauncher))
        {
            if (!OperatingSystem.IsWindows())
            {
                return new SerenaRun(
                    false, -1, "", "",
                    $"{proxyLauncher} is a Windows command script and cannot run on this OS");
            }

            var command = string.Join(
                " ",
                new[] { proxyLauncher }.Concat(arguments).Select(argument => $"\"{argument}\""));
            try
            {
                var result = await ProcessRunner.RunAsync(
                    "cmd.exe", $"/d /s /c \"{command}\"", workingDirectory, cancellationToken);
                return new SerenaRun(true, result.ExitCode, result.StdOut, result.StdErr, null);
            }
            catch (Win32Exception ex)
            {
                return new SerenaRun(false, -1, "", "", ex.Message);
            }
        }

        try
        {
            var direct = await ProcessRunner.RunAsync(proxyLauncher, arguments, workingDirectory, cancellationToken);
            return new SerenaRun(true, direct.ExitCode, direct.StdOut, direct.StdErr, null);
        }
        catch (Win32Exception ex)
        {
            return new SerenaRun(false, -1, "", "", $"could not start {proxyLauncher}: {ex.Message}");
        }
    }

    static bool LooksLikePath(string value)
        => Path.IsPathRooted(value)
           || value.Contains('/')
           || value.Contains('\\');

    static bool IsCommandScript(string value)
        => value.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
           || value.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
}