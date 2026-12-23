using IssueWorktree.Features.Build;
using TUnit.Assertions;
using TUnit.Core;

namespace IssueWorktree.Tests;

public sealed class HarnessConfigTests
{
    static string NewTree(string? json = null)
    {
        var root = Path.Combine(Path.GetTempPath(), "worktree-config-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        if (json is not null)
        {
            var directory = Path.Combine(root, ".solodotnetharness");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "harness.json"), json);
        }

        return root;
    }

    [Test]
    public async Task Base_branch_read_from_harness_json()
    {
        var root = NewTree("""{ "baseBranch": "master" }""");
        try
        {
            var config = HarnessConfig.Load(root);

            await Assert.That(config?.BaseBranch).IsEqualTo("master");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Resolve_prefers_explicit_base()
    {
        var root = NewTree("""{ "baseBranch": "master" }""");
        try
        {
            var branch = HarnessConfig.ResolveBaseBranch(root, "release", "dev");

            await Assert.That(branch).IsEqualTo("release");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Resolve_uses_harness_base_branch()
    {
        var root = NewTree("""{ "baseBranch": "master" }""");
        try
        {
            var branch = HarnessConfig.ResolveBaseBranch(root, null, "dev");

            await Assert.That(branch).IsEqualTo("master");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Resolve_falls_back_when_field_is_missing()
    {
        var root = NewTree("""{ "solution": "Source Code/App.slnx" }""");
        try
        {
            var branch = HarnessConfig.ResolveBaseBranch(root, null, "dev");

            await Assert.That(branch).IsEqualTo("dev");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Resolve_falls_back_when_file_is_missing()
    {
        var root = NewTree();
        try
        {
            var branch = HarnessConfig.ResolveBaseBranch(root, null, "dev");

            await Assert.That(branch).IsEqualTo("dev");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Empty_base_branch_throws()
    {
        var root = NewTree("""{ "baseBranch": "" }""");
        try
        {
            await Assert.That(() => HarnessConfig.ResolveBaseBranch(root, null, "dev"))
                .Throws<LanguageException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
