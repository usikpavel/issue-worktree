using System.Text;
using System.Text.RegularExpressions;
using Issues.Core.Features.Locate;

namespace IssueWorktree.Features.Start;

/// <summary>
/// Slug for the branch and the directory: Latin letters, kebab-case, at most 40 characters. Task
/// titles may be Cyrillic, so they are transliterated; the number and the category are stripped.
/// </summary>
public static class TitleSlug
{
    private const int MaxLength = 40;

    private static readonly Dictionary<char, string> Letters = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e",
        ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m",
        ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['у'] = "u",
        ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "shch",
        ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
    };

    private static readonly Regex NumberPrefix = new(@"^\d+(?:\.\d+)*\.?\s*", RegexOptions.Compiled);
    private static readonly Regex CategoryPrefix = new(
        @"^(?:Feat|Bug|Refactor|Docs|Test|Research)\s*[—–-]\s*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex NotAllowed = new("[^a-z0-9]+", RegexOptions.Compiled);

    public static string FromIssue(LocatedIssue issue)
    {
        var firstLine = File.ReadLines(issue.FullPath).FirstOrDefault(line => line.Trim().Length > 0) ?? "";
        var title = StripPrefixes(firstLine);
        if (title.Length == 0)
        {
            title = StripPrefixes(Path.GetFileNameWithoutExtension(issue.Name));
        }

        return Slugify(title);
    }

    public static string FromTitle(string title) => Slugify(StripPrefixes(title));

    public static string Slugify(string title)
    {
        var builder = new StringBuilder(title.Length);
        foreach (var symbol in title.ToLowerInvariant())
        {
            if (Letters.TryGetValue(symbol, out var latin))
            {
                builder.Append(latin);
            }
            else if (symbol is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(symbol);
            }
            else
            {
                builder.Append(' ');
            }
        }

        var slug = NotAllowed.Replace(builder.ToString(), "-").Trim('-');
        if (slug.Length > MaxLength)
        {
            slug = slug[..MaxLength];
            var lastHyphen = slug.LastIndexOf('-');
            if (lastHyphen > MaxLength / 2)
            {
                slug = slug[..lastHyphen];
            }

            slug = slug.Trim('-');
        }

        return slug.Length == 0 ? "task" : slug;
    }

    private static string StripPrefixes(string line)
    {
        var text = line.Trim().TrimStart('#').Trim();
        text = NumberPrefix.Replace(text, "");
        text = CategoryPrefix.Replace(text, "");
        return text.Trim();
    }
}
