namespace IssueWorktree.Common.Text;

/// <summary>
/// Extracts JSON from tool output: a wrapper or a build step may print a line before the payload,
/// so parsing the whole output from the first character fails. The start is the first `{` or `[`
/// followed by a structure character (a quote, a bracket); the end is found by bracket balance with
/// string and escape awareness. Handles both compact single-line and pretty-printed JSON.
/// </summary>
public static class JsonPayload
{
    public static string? Extract(string output)
    {
        var start = FindStart(output);
        if (start < 0)
            return null;

        var end = FindEnd(output, start);
        return end < 0 ? null : output[start..(end + 1)];
    }

    static int FindStart(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] is not ('{' or '['))
                continue;

            var next = NextNonSpace(text, index + 1);
            if (next < text.Length && text[next] is '"' or '{' or '[' or '}' or ']')
                return index;
        }

        return -1;
    }

    static int FindEnd(string text, int start)
    {
        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var index = start; index < text.Length; index++)
        {
            var symbol = text[index];

            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (symbol == '\\')
                {
                    escaped = true;
                }
                else if (symbol == '"')
                {
                    inString = false;
                }

                continue;
            }

            switch (symbol)
            {
                case '"':
                    inString = true;
                    break;
                case '{' or '[':
                    depth++;
                    break;
                case '}' or ']':
                    depth--;
                    if (depth == 0)
                        return index;
                    break;
            }
        }

        return -1;
    }

    static int NextNonSpace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;
        return index;
    }
}
