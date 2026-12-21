using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common.Repo;

namespace IssueWorktree.Tests;

public sealed class RepoLocatorTests
{
    static string TempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    [Test]
    public async Task Finds_the_root_by_git_directory_or_file()
    {
        var root = TempDirectory();
        try
        {
            var nested = Path.Combine(root, "src", "app");
            Directory.CreateDirectory(nested);
            Directory.CreateDirectory(Path.Combine(root, ".git"));

            var found = RepoLocator.Find(nested);

            await Assert.That(found).IsEqualTo(Path.GetFullPath(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Finds_the_root_by_git_file_in_a_worktree()
    {
        var root = TempDirectory();
        try
        {
            var nested = Path.Combine(root, "src");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(root, ".git"), "gitdir: /somewhere/.git/worktrees/1");

            var found = RepoLocator.Find(nested);

            await Assert.That(found).IsEqualTo(Path.GetFullPath(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Explicit_repo_wins_over_environment_and_current_directory()
    {
        var root = TempDirectory();
        var exe = TempDirectory();
        try
        {
            var resolved = RepoLocator.Resolve(
                Path.Combine(root, "explicit"), "env-repo", root, exe);

            await Assert.That(resolved).IsEqualTo(Path.GetFullPath(Path.Combine(root, "explicit")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(exe, recursive: true);
        }
    }

    [Test]
    public async Task Environment_variable_wins_over_current_directory_and_exe()
    {
        var root = TempDirectory();
        var exe = TempDirectory();
        try
        {
            var resolved = RepoLocator.Resolve(null, root, exe, exe);

            await Assert.That(resolved).IsEqualTo(Path.GetFullPath(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
            Directory.Delete(exe, recursive: true);
        }
    }

    [Test]
    public async Task Current_directory_wins_over_exe_directory()
    {
        var current = TempDirectory();
        var exe = TempDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(current, ".git"));
            Directory.CreateDirectory(Path.Combine(exe, ".git"));

            var resolved = RepoLocator.Resolve(null, null, current, exe);

            await Assert.That(resolved).IsEqualTo(Path.GetFullPath(current));
        }
        finally
        {
            Directory.Delete(current, recursive: true);
            Directory.Delete(exe, recursive: true);
        }
    }

    [Test]
    public async Task Exe_directory_is_the_last_resort()
    {
        var current = TempDirectory();
        var exe = TempDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(exe, ".git"));

            var resolved = RepoLocator.Resolve(null, null, current, exe);

            await Assert.That(resolved).IsEqualTo(Path.GetFullPath(exe));
        }
        finally
        {
            Directory.Delete(current, recursive: true);
            Directory.Delete(exe, recursive: true);
        }
    }

    [Test]
    public async Task No_root_returns_null()
    {
        var current = TempDirectory();
        var exe = TempDirectory();
        try
        {
            var resolved = RepoLocator.Resolve(null, null, current, exe);

            await Assert.That(resolved).IsNull();
        }
        finally
        {
            Directory.Delete(current, recursive: true);
            Directory.Delete(exe, recursive: true);
        }
    }
}
