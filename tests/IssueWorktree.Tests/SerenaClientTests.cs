using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Status;

namespace IssueWorktree.Tests;

/// <summary>
/// `SerenaClient.RunAsync`: a path with a space reaches the launcher as one argument.
/// On Windows a `.cmd` script runs through `cmd.exe`, which parses the command line again,
/// so the client quotes every argument itself; on Unix a launcher runs directly with an argument list.
/// </summary>
public sealed class SerenaClientTests
{
    [Test]
    public async Task Passes_Path_With_Space_As_One_Argument()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N") + " with space");
        Directory.CreateDirectory(directory);
        try
        {
            var launcher = OperatingSystem.IsWindows()
                ? Path.Combine(directory, "echo-args.cmd")
                : Path.Combine(directory, "echo-args.sh");

            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(
                    launcher,
                    "@echo off\r\n"
                    + ":loop\r\n"
                    + "if \"%~1\"==\"\" goto end\r\n"
                    + "echo [%~1]\r\n"
                    + "shift\r\n"
                    + "goto loop\r\n"
                    + ":end\r\n");
            }
            else
            {
                File.WriteAllText(launcher, "#!/bin/sh\nfor arg in \"$@\"; do printf '[%s]\\n' \"$arg\"; done\n");
                File.SetUnixFileMode(
                    launcher,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            const string path = @"D:\Dev_AiAgent\.my_harness worktrees\72-example";
            var client = new SerenaClient(launcher);

            var run = await client.RunAsync(["stop", path], CancellationToken.None);

            await Assert.That(run.Available).IsTrue();
            await Assert.That(run.ExitCode).IsEqualTo(0);
            var lines = run.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            await Assert.That(lines).Contains("[stop]");
            await Assert.That(lines).Contains($"[{path}]");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Windows_command_script_is_refused_on_unix_with_a_clear_reason()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Path.Combine(
            Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var launcher = Path.Combine(directory, "echo-args.cmd");
            File.WriteAllText(launcher, "@echo off\r\necho hi\r\n");

            var run = await new SerenaClient(launcher).RunAsync(["status"], CancellationToken.None);

            await Assert.That(run.Available).IsFalse();
            await Assert.That(run.Error!).Contains("Windows command script");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Missing_launcher_is_reported_as_unavailable()
    {
        var missing = Path.Combine(Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N"), "missing.cmd");

        var run = await new SerenaClient(missing).RunAsync(["status"], CancellationToken.None);

        await Assert.That(run.Available).IsFalse();
        await Assert.That(run.Error!).Contains("not found");
    }
}
