using System.Text;

namespace IssueWorktree.Common.Text;

/// <summary>
/// UTF-8 output for the tool. The console code page is not changed: it is shared by every process in
/// the window, and changing it breaks the shell output. When stdout or stderr is redirected (pipe,
/// file), it is replaced with a UTF-8 writer, so non-ASCII text survives capture; in a real console
/// .NET writes Unicode itself.
/// </summary>
public static class ConsoleOutput
{
    static bool _applied;

    /// <summary>Switches stdout/stderr to UTF-8 when they are redirected. No console - no problem.</summary>
    public static void Utf8()
    {
        if (_applied) { return; }
        _applied = true;

        try
        {
            if (Console.IsOutputRedirected)
            {
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            }

            if (Console.IsErrorRedirected)
            {
                Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
            }
        }
        catch (IOException)
        {
            // No console (a service) - print as is.
        }
        catch (System.Security.SecurityException)
        {
            // No permission - same.
        }
    }

    /// <summary>
    /// Writes a ready report in one call. A host can lose the tail when a tool writes many small
    /// lines and exits at once; one write, like JSON, arrives whole.
    /// </summary>
    public static void Write(string text) => Console.Out.Write(text);

    /// <summary>A ready text made of lines: every line ends with a newline.</summary>
    public static string Lines(IEnumerable<string> lines)
        => string.Join(Environment.NewLine, lines) + Environment.NewLine;
}
