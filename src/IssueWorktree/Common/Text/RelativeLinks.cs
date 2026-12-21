using System.Text;

namespace IssueWorktree.Common.Text;

/// <summary>Rewritten text and targets that were broken before the move (left as is).</summary>
public sealed record RelativeLinkRewrite(string Text, IReadOnlyList<string> BrokenTargets);

/// <summary>
/// Relative markdown links when a file moves: the target is resolved from the old directory and
/// rebuilt from the new one. Code, URLs, anchors and broken targets are left alone; broken targets
/// are returned for a warning. Inbound links are a separate case: the target is compared with the
/// moved file and rebuilt from the directory of its own file; everything else stays as is.
/// </summary>
public static class RelativeLinks
{
    public static RelativeLinkRewrite Rewrite(string text, string oldDirectory, string newDirectory)
    {
        var broken = new List<string>();
        var rewritten = MapTargets(text, raw => RewriteTarget(raw, oldDirectory, newDirectory, broken));
        return new RelativeLinkRewrite(rewritten, broken);
    }

    /// <summary>
    /// Links **to** the moved file from another file: a target that resolves to <paramref name="oldFullPath"/>
    /// is rebuilt from the directory of its own file to <paramref name="newFullPath"/>. Other links are untouched.
    /// </summary>
    public static string RewriteInbound(string text, string fileDirectory, string oldFullPath, string newFullPath)
    {
        var oldFull = Path.GetFullPath(oldFullPath);
        var newFull = Path.GetFullPath(newFullPath);
        return MapTargets(text, raw => RewriteInboundTarget(raw, fileDirectory, oldFull, newFull));
    }

    /// <summary>Shared parsing: fenced code is skipped, every link target is passed to <paramref name="map"/>.</summary>
    static string MapTargets(string text, Func<string, string> map)
    {
        var lines = text.Split((char)10);
        var inFence = false;
        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            if (!inFence)
                lines[index] = MapLine(lines[index], map);
        }

        return string.Join((char)10, lines);
    }

    static string MapLine(string line, Func<string, string> map)
    {
        var marker = ((char)93).ToString() + "(";
        var builder = new StringBuilder();
        var index = 0;
        while (true)
        {
            var position = line.IndexOf(marker, index, StringComparison.Ordinal);
            if (position < 0)
            {
                builder.Append(line, index, line.Length - index);
                return builder.ToString();
            }

            var targetStart = position + 2;
            var wrapped = targetStart < line.Length && line[targetStart] == '<';
            var close = wrapped
                ? line.IndexOf('>', targetStart + 1)
                : line.IndexOf(')', targetStart);
            if (close < 0)
            {
                builder.Append(line, index, line.Length - index);
                return builder.ToString();
            }

            var targetEnd = wrapped ? close + 1 : close;
            if (wrapped && (targetEnd >= line.Length || line[targetEnd] != ')'))
            {
                builder.Append(line, index, targetEnd - index);
                index = targetEnd;
                continue;
            }

            var raw = line.Substring(targetStart, targetEnd - targetStart);
            builder.Append(line, index, targetStart - index);
            builder.Append(map(raw));
            builder.Append(')');
            index = targetEnd + 1;
        }
    }

    static string RewriteTarget(string raw, string oldDirectory, string newDirectory, List<string> broken)
    {
        var (wrapped, target) = Unwrap(raw);
        if (!IsRelative(target))
            return raw;

        var (path, anchor) = SplitAnchor(target);
        var absolute = Resolve(oldDirectory, path);
        if (!File.Exists(absolute) && !Directory.Exists(absolute))
        {
            broken.Add(target);
            return raw;
        }

        return Rebuild(wrapped, newDirectory, absolute, anchor);
    }

    static string RewriteInboundTarget(string raw, string fileDirectory, string oldFull, string newFull)
    {
        var (wrapped, target) = Unwrap(raw);
        if (!IsRelative(target))
            return raw;

        var (path, anchor) = SplitAnchor(target);
        if (path.Length == 0)
            return raw;

        var absolute = Resolve(fileDirectory, path);
        if (!string.Equals(absolute, oldFull, StringComparison.Ordinal))
            return raw;

        return Rebuild(wrapped, fileDirectory, newFull, anchor);
    }

    static (bool Wrapped, string Target) Unwrap(string raw)
    {
        var wrapped = raw.Length > 1 && raw[0] == '<' && raw[^1] == '>';
        return (wrapped, wrapped ? raw[1..^1] : raw);
    }

    static (string Path, string Anchor) SplitAnchor(string target)
    {
        var hash = target.IndexOf('#');
        return hash < 0 ? (target, string.Empty) : (target[..hash], target[hash..]);
    }

    static string Resolve(string directory, string path)
        => Path.GetFullPath(Path.Combine(directory, path.Replace('/', Path.DirectorySeparatorChar)));

    static string Rebuild(bool wrapped, string directory, string absolute, string anchor)
    {
        var relative = Path.GetRelativePath(directory, absolute).Replace(Path.DirectorySeparatorChar, '/');
        var rewritten = relative + anchor;
        return wrapped || rewritten.Contains(' ') ? $"<{rewritten}>" : rewritten;
    }

    static bool IsRelative(string target) =>
        target.Length > 0
        && !target.StartsWith('#')
        && !target.StartsWith('/')
        && !target.Contains("://", StringComparison.Ordinal)
        && !target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
}
