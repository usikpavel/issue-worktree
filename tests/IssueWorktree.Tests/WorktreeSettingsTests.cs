using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common;

namespace IssueWorktree.Tests;

[NotInParallel]
public sealed class WorktreeSettingsTests
{
    [Test]
    public async Task Local_file_overrides_non_empty_values()
    {
        var directory = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        var local = Directory.CreateTempSubdirectory("worktree-settings-local-").FullName;
        try
        {
            Write(directory, "appsettings.json", "{\"WorktreesRoot\":\"base-root\",\"BaseBranch\":\"dev\"}");
            Write(local, "appsettings.Local.json", "{\"WorktreesRoot\":\"local-root\",\"BaseBranch\":\"main\"}");

            var settings = WorktreeSettings.LoadFrom(directory, local);

            await Assert.That(settings.WorktreesRoot).IsEqualTo("local-root");
            await Assert.That(settings.BaseBranch).IsEqualTo("main");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
            Directory.Delete(local, recursive: true);
        }
    }

    [Test]
    public async Task Missing_local_file_keeps_base_values()
    {
        var directory = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        var local = Directory.CreateTempSubdirectory("worktree-settings-local-").FullName;
        try
        {
            Write(directory, "appsettings.json", "{\"WorktreesRoot\":\"base-root\",\"BaseBranch\":\"dev\"}");

            var settings = WorktreeSettings.LoadFrom(directory, local);

            await Assert.That(settings.WorktreesRoot).IsEqualTo("base-root");
            await Assert.That(settings.BaseBranch).IsEqualTo("dev");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
            Directory.Delete(local, recursive: true);
        }
    }

    [Test]
    public async Task Empty_local_values_do_not_erase_base_values()
    {
        var directory = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        var local = Directory.CreateTempSubdirectory("worktree-settings-local-").FullName;
        try
        {
            Write(directory, "appsettings.json", "{\"WorktreesRoot\":\"base-root\",\"BaseBranch\":\"dev\"}");
            Write(local, "appsettings.Local.json", "{\"WorktreesRoot\":\"\",\"BaseBranch\":\"\"}");

            var settings = WorktreeSettings.LoadFrom(directory, local);

            await Assert.That(settings.WorktreesRoot).IsEqualTo("base-root");
            await Assert.That(settings.BaseBranch).IsEqualTo("dev");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
            Directory.Delete(local, recursive: true);
        }
    }

    [Test]
    public async Task Local_settings_live_outside_the_package_directory()
    {
        var directory = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        var local = Directory.CreateTempSubdirectory("worktree-settings-local-").FullName;
        try
        {
            Write(directory, "appsettings.json", "{\"WorktreesRoot\":\"\",\"BaseBranch\":\"dev\"}");
            Write(local, "appsettings.Local.json", "{\"WorktreesRoot\":\"appdata-root\"}");

            var settings = WorktreeSettings.LoadForTree(directory, local);

            await Assert.That(settings.WorktreesRoot).IsEqualTo("appdata-root");
            await Assert.That(settings.BaseBranch).IsEqualTo("dev");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
            Directory.Delete(local, recursive: true);
        }
    }

    [Test]
    public async Task AppData_directory_is_issue_worktree_under_local_app_data()
    {
        var previous = Environment.GetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR");
        Environment.SetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR", null);
        try
        {
            var directory = WorktreeSettings.AppDataDirectory();

            await Assert.That(Path.GetFileName(directory)).IsEqualTo("issue-worktree");
        }
        finally
        {
            Environment.SetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR", previous);
        }
    }

    [Test]
    public async Task AppData_directory_can_be_overridden_by_environment()
    {
        var previous = Environment.GetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR");
        var custom = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        Environment.SetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR", custom);
        try
        {
            await Assert.That(WorktreeSettings.AppDataDirectory()).IsEqualTo(custom);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ISSUE_WORKTREE_LOCAL_DIR", previous);
            Directory.Delete(custom, recursive: true);
        }
    }

    [Test]
    public async Task Default_root_is_dotted_sibling_of_repo()
    {
        var parent = Directory.CreateTempSubdirectory("worktree-settings-").FullName;
        try
        {
            var repo = Path.Combine(parent, "repo");

            var root = WorktreeSettings.DefaultWorktreesRoot(repo);

            await Assert.That(root).IsEqualTo(Path.Combine(parent, ".repo worktrees"));
        }
        finally
        {
            Directory.Delete(parent, recursive: true);
        }
    }

    static void Write(string directory, string name, string json)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), json);
    }
}
