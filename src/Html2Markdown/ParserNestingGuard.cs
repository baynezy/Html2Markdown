using System.Runtime.CompilerServices;
using AngleSharp.Html.Parser;
using AngleSharp.Html.Parser.Tokens;
using AngleSharp.Text;

namespace Html2Markdown;

/// <summary>
/// Stops the HTML parser from overflowing the stack or allocating too much memory on malicious input.
/// </summary>
/// <remarks>
/// After a <c>&lt;pre&gt;</c> or <c>&lt;listing&gt;</c> start tag, AngleSharp reads the next token and dispatches it
/// recursively (<c>HtmlDomBuilder.PreventNewLine</c>), so a run of directly adjacent <c>&lt;pre&gt;</c> or
/// <c>&lt;listing&gt;</c> start tags grows the stack with every tag and crashes the process before the renderer runs.
/// The parser invokes <see cref="OnToken"/> for every token before dispatching it, including within that recursion,
/// so throwing from here unwinds the parse safely. The state is thread-static because the parser is shared and
/// parses synchronously on the calling thread.
/// <para>
/// An audit of AngleSharp 1.11.1 (#909) found that <c>PreventNewLine</c> is the only place where the tree builder
/// reads a further token while dispatching one, and that only <c>&lt;pre&gt;</c> and <c>&lt;listing&gt;</c> can chain
/// it (a <c>&lt;textarea&gt;</c> switches the tokenizer to RCDATA, so its next token cannot be another start tag).
/// Every other reprocessing path re-dispatches the same token a bounded number of times, which is why the guard
/// only watches these two tags. Repeat the audit when upgrading AngleSharp.
/// </para>
/// <para>
/// The parser also reopens formatting tags that are not closed, such as <c>&lt;b&gt;</c>, in every later paragraph, so
/// a small document can describe millions of elements. AngleSharp does not report the elements that it reopens
/// (<c>HtmlParserOptions.OnCreated</c> is not called for them), so the guard limits the memory that the thread allocates
/// while it parses. That relies on parsing being synchronous, like the thread-static state.
/// </para>
/// </remarks>
internal static class ParserNestingGuard
{
    /// <summary>
    /// The longest run of adjacent tags that is always safe to parse without the guard, even on small thread stacks.
    /// </summary>
    internal const int UnguardedTagLimit = 32;

    /// <summary>
    /// The number of bytes that parsing may allocate for any document, however short its HTML is.
    /// </summary>
    internal const long MinAllocationLimit = 64 * 1024 * 1024;

    // Parsing ordinary HTML allocates up to about 100 bytes per character, even if it consists of tiny elements.
    private const long AllocatedBytesPerHtmlCharacter = 500;

    [ThreadStatic] private static int _maxDepth;

    [ThreadStatic] private static int _adjacentRun;

    [ThreadStatic] private static long _allocationLimit;

    /// <summary>
    /// Determines whether the HTML could contain a run of adjacent <c>&lt;pre&gt;</c> or <c>&lt;listing&gt;</c> start
    /// tags that is either unsafe to parse or longer than <paramref name="maxDepth"/>, or formatting tags that the parser
    /// has to reopen. Watching every token has a measurable cost, so the guard is only used for input that needs it.
    /// </summary>
    internal static bool IsRequired(string html, int maxDepth)
    {
        var limit = Math.Min(maxDepth, UnguardedTagLimit);
        var count = CountOccurrences(html, "<pre", 0, limit);
        count = CountOccurrences(html, "<listing", count, limit);

        return count > limit || FormattingTagScanner.MayReopenTags(html);
    }

    /// <summary>
    /// Gets the number of bytes that parsing HTML with the supplied length may allocate.
    /// </summary>
    internal static long GetMaxAllocatedBytes(int htmlLength) =>
        Math.Max(MinAllocationLimit, htmlLength * AllocatedBytesPerHtmlCharacter);

    internal static void Begin(int maxDepth, long maxAllocatedBytes)
    {
        _allocationLimit = GC.GetAllocatedBytesForCurrentThread() + maxAllocatedBytes;
        _maxDepth = maxDepth;
        _adjacentRun = 0;
    }

    internal static void OnToken(HtmlToken token, TextRange range)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new HtmlNestingTooDeepException(_maxDepth, new InsufficientExecutionStackException());
        }

        if (GC.GetAllocatedBytesForCurrentThread() > _allocationLimit)
        {
            throw HtmlNestingTooDeepException.ForTooManyElements(_maxDepth);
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