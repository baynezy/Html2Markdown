using System.Runtime.CompilerServices;
using AngleSharp.Html.Parser;
using AngleSharp.Html.Parser.Tokens;
using AngleSharp.Text;

namespace Html2Markdown;

/// <summary>
/// Stops the HTML parser from overflowing the stack on maliciously nested input.
/// </summary>
/// <remarks>
/// After a <c>&lt;pre&gt;</c> or <c>&lt;listing&gt;</c> start tag, AngleSharp reads the next token and dispatches it
/// recursively (<c>HtmlDomBuilder.PreventNewLine</c>), so a run of directly adjacent <c>&lt;pre&gt;</c> or
/// <c>&lt;listing&gt;</c> start tags grows the stack with every tag and crashes the process before the renderer runs.
/// The parser invokes <see cref="OnToken"/> for every token before dispatching it, including within that recursion,
/// so throwing from here unwinds the parse safely. The state is thread-static because the parser is shared and
/// parses synchronously on the calling thread.
/// </remarks>
internal static class ParserNestingGuard
{
    /// <summary>
    /// The longest run of adjacent tags that is always safe to parse without the guard, even on small thread stacks.
    /// </summary>
    internal const int UnguardedTagLimit = 32;

    [ThreadStatic] private static int _maxDepth;

    [ThreadStatic] private static int _adjacentRun;

    /// <summary>
    /// Determines whether the HTML could contain a run of adjacent <c>&lt;pre&gt;</c> or <c>&lt;listing&gt;</c> start
    /// tags that is either unsafe to parse or longer than <paramref name="maxDepth"/>. Watching every token has a
    /// measurable cost, so the guard is only used for input that contains enough candidate tags to matter.
    /// </summary>
    internal static bool IsRequired(string html, int maxDepth)
    {
        var limit = Math.Min(maxDepth, UnguardedTagLimit);
        var count = CountOccurrences(html, "<pre", 0, limit);
        count = CountOccurrences(html, "<listing", count, limit);

        return count > limit;
    }

    internal static void Begin(int maxDepth)
    {
        _maxDepth = maxDepth;
        _adjacentRun = 0;
    }

    internal static void OnToken(HtmlToken token, TextRange range)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new HtmlNestingTooDeepException(_maxDepth, new InsufficientExecutionStackException());
        }

        if (token.Type != HtmlTokenType.StartTag || token.Name is not ("pre" or "listing"))
        {
            _adjacentRun = 0;
            return;
        }

        if (++_adjacentRun > _maxDepth)
        {
            throw new HtmlNestingTooDeepException(_maxDepth);
        }
    }

    // Adds the occurrences of the value to the count, stopping as soon as the count exceeds the limit.
    private static int CountOccurrences(string html, string value, int count, int limit)
    {
        var remaining = html.AsSpan();
        while (count <= limit)
        {
            var index = remaining.IndexOf(value, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                break;
            }

            count++;
            remaining = remaining[(index + value.Length)..];
        }

        return count;
    }
}