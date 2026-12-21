using System.Text;
using TUnit.Assertions;
using TUnit.Core;
using IssueWorktree.Common.Text;

namespace IssueWorktree.Tests;

/// <summary>
/// Reading text: a BOM is recognized, a foreign encoding is an error, not a silent replacement
/// with `U+FFFD`.
/// </summary>
public sealed class Utf8TextFileTests
{
    static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "worktree-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    static string WriteFile(string directory, string name, byte[] content)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    static byte[] WithBom(string text) =>
        new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(text)).ToArray();

    [Test]
    public async Task Read_Utf8WithoutBom_ReturnsText()
    {
        var directory = NewDirectory();
        try
        {
            var path = WriteFile(directory, "a.md", Encoding.UTF8.GetBytes("Привет"));

            var (text, hasBom) = Utf8TextFile.Read(path);

            await Assert.That(text).IsEqualTo("Привет");
            await Assert.That(hasBom).IsFalse();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Read_Utf8WithBom_StripsBomAndReportsIt()
    {
        var directory = NewDirectory();
        try
        {
            var path = WriteFile(directory, "a.md", WithBom("Привет"));

            var (text, hasBom) = Utf8TextFile.Read(path);

            await Assert.That(text).IsEqualTo("Привет");
            await Assert.That(hasBom).IsTrue();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Read_Cp1251_Throws()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var directory = NewDirectory();
        try
        {
            var path = WriteFile(directory, "a.md", Encoding.GetEncoding(1251).GetBytes("Привет"));

            var thrown = false;
            try
            {
                Utf8TextFile.Read(path);
            }
            catch (TextEncodingException)
            {
                thrown = true;
            }

            await Assert.That(thrown).IsTrue();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Read_Utf16_Throws()
    {
        var directory = NewDirectory();
        try
        {
            var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("Привет")).ToArray();
            var path = WriteFile(directory, "a.md", bytes);

            var thrown = false;
            try
            {
                Utf8TextFile.Read(path);
            }
            catch (TextEncodingException)
            {
                thrown = true;
            }

            await Assert.That(thrown).IsTrue();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Write_KeepsBomFlag()
    {
        var directory = NewDirectory();
        try
        {
            var path = WriteFile(directory, "a.md", WithBom("старое"));

            var (text, hasBom) = Utf8TextFile.Read(path);
            Utf8TextFile.Write(path, text + "-новое", hasBom);

            var bytes = File.ReadAllBytes(path);
            await Assert.That(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF).IsTrue();
            await Assert.That(File.ReadAllText(path, Encoding.UTF8)).IsEqualTo("старое-новое");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
