using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Features.Build;

namespace IssueWorktree.Tests;

public sealed class LanguageDetectorTests
{
    static string NewTree(params string[] files)
    {
        var root = Path.Combine(Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        foreach (var file in files)
        {
            var path = Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{}");
        }

        return root;
    }

    [Test]
    public async Task Dotnet_markers_are_detected_and_need_a_build()
    {
        var root = NewTree("App.slnx");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Dotnet);
            await Assert.That(plan.NeedsBuild).IsTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Dotnet_without_launcher_or_solution_has_no_command()
    {
        var root = NewTree("App.slnx");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.BuildCommand).IsNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Dotnet_uses_the_solution_from_harness_json()
    {
        var root = NewTree(
            ".solodotnetharness/harness.json",
            "Source Code/App.slnx");
        File.WriteAllText(
            Path.Combine(root, ".solodotnetharness", "harness.json"),
            """{"solution":"Source Code/App.slnx"}""");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Dotnet);
            await Assert.That(plan.BuildCommand).IsNotNull();
            await Assert.That(plan.BuildCommand!).Contains("dotnet build");
            await Assert.That(plan.BuildCommand!).Contains("App.slnx");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Python_does_not_need_a_build()
    {
        var root = NewTree("pyproject.toml");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Python);
            await Assert.That(plan.NeedsBuild).IsFalse();
            await Assert.That(plan.BuildCommand).IsNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task TypeScript_does_not_need_a_build()
    {
        var root = NewTree("package.json");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.TypeScript);
            await Assert.That(plan.NeedsBuild).IsFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Rust_and_go_need_a_build_with_default_commands()
    {
        var rust = NewTree("Cargo.toml");
        var go = NewTree("go.mod");
        try
        {
            var rustPlan = LanguageDetector.Detect(rust);
            var goPlan = LanguageDetector.Detect(go);

            await Assert.That(rustPlan.Language).IsEqualTo(LanguageDetector.Rust);
            await Assert.That(rustPlan.BuildCommand).IsEqualTo("cargo check");
            await Assert.That(goPlan.Language).IsEqualTo(LanguageDetector.Go);
            await Assert.That(goPlan.BuildCommand).IsEqualTo("go build ./...");
        }
        finally
        {
            Directory.Delete(rust, recursive: true);
            Directory.Delete(go, recursive: true);
        }
    }

    [Test]
    public async Task Two_languages_in_one_directory_are_refused_with_a_hint()
    {
        var root = NewTree("package.json", "Cargo.toml");
        try
        {
            var exception = await CatchAsync(() => LanguageDetector.Detect(root));

            await Assert.That(exception).IsNotNull();
            await Assert.That(exception!.Code).IsEqualTo(2);
            await Assert.That(exception.Message).Contains("worktree.projects");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Nothing_found_means_unknown_and_no_build()
    {
        var root = NewTree("README.md");
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Unknown);
            await Assert.That(plan.NeedsBuild).IsFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Worktree_projects_overrides_auto_detection()
    {
        var root = NewTree(
            "package.json",
            ".solodotnetharness/harness.json");
        File.WriteAllText(
            Path.Combine(root, ".solodotnetharness", "harness.json"),
            """
            {
              "worktree": {
                "projects": [
                  { "path": ".", "language": "python", "build": "make check" }
                ]
              }
            }
            """);
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Python);
            await Assert.That(plan.BuildCommand).IsEqualTo("make check");
            await Assert.That(plan.NeedsBuild).IsTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Empty_build_in_config_means_no_build()
    {
        var root = NewTree(
            "App.slnx",
            ".solodotnetharness/harness.json");
        File.WriteAllText(
            Path.Combine(root, ".solodotnetharness", "harness.json"),
            """
            {
              "worktree": {
                "projects": [
                  { "path": ".", "language": "dotnet", "build": "" }
                ]
              }
            }
            """);
        try
        {
            var plan = LanguageDetector.Detect(root);

            await Assert.That(plan.Language).IsEqualTo(LanguageDetector.Dotnet);
            await Assert.That(plan.NeedsBuild).IsFalse();
            await Assert.That(plan.BuildCommand).IsNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task Unknown_language_in_config_is_refused()
    {
        var root = NewTree(
            ".solodotnetharness/harness.json",
            "web/index.html");
        File.WriteAllText(
            Path.Combine(root, ".solodotnetharness", "harness.json"),
            """
            {
              "worktree": {
                "projects": [
                  { "path": "web", "language": "cobol" }
                ]
              }
            }
            """);
        try
        {
            var exception = await CatchAsync(() => LanguageDetector.Detect(root));

            await Assert.That(exception).IsNotNull();
            await Assert.That(exception!.Code).IsEqualTo(1);
            await Assert.That(exception.Message).Contains("cobol");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    static async Task<LanguageException?> CatchAsync(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (LanguageException ex)
        {
            return ex;
        }
    }
}
