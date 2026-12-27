using System.Buffers;

namespace Html2Markdown;

/// <summary>
/// Recognises HTML in which every formatting tag is closed before any other element starts or ends.
/// </summary>
/// <remarks>
/// The HTML parser reopens formatting tags that are still open when the element around them ends, with all of their
/// attributes, in everything that follows. A single tag can therefore multiply the size of the document. HTML that this
/// scanner accepts cannot do that.
/// <para>
/// The scanner is not a parser. It only accepts the few forms that it can read in exactly the same way as the parser, and
/// rejects everything else. A <c>&lt;</c> is never skipped, not even in an attribute value, so a formatting tag cannot be
/// hidden from it.
/// </para>
/// </remarks>
internal static class FormattingTagScanner
{
    /// <summary>
    /// The deepest nesting of formatting tags that the scanner accepts.
    /// </summary>
    private const int MaxNesting = 8;

    private static readonly SearchValues<char> AttributeNameCharacters =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_:.-");

    private static readonly SearchValues<char> UnquotedValueTerminators = SearchValues.Create(" \t\r\n\f\"'<>=`");

    /// <summary>
    /// Determines whether the parser might have to reopen formatting tags in the HTML.
    /// </summary>
    internal static bool MayReopenTags(ReadOnlySpan<char> html)
    {
        Span<Range> openTags = stackalloc Range[MaxNesting];
        var openCount = 0;
        var position = 0;
        while (html[position..].IndexOf('<') is var offset and >= 0)
        {
            position += offset + 1;
            var isEndTag = html[position..].StartsWith('/');
            var nameStart = isEndTag ? position + 1 : position;
            var nameRange = nameStart..(nameStart + GetNameLength(html[nameStart..]));
            var name = html[nameRange];
            if (openCount == 0 && (isEndTag || !IsFormattingTag(name)))
            {
                continue;
            }

            position = nameRange.End.Value;
            var isRecognised = isEndTag
                ? TryCloseTag(html, nameRange, openTags, ref openCount)
                : TryOpenTag(html, nameRange, openTags, ref openCount, ref position);
            if (!isRecognised)
            {
                return true;
            }
        }

        return openCount > 0;
    }

    private static bool TryCloseTag(ReadOnlySpan<char> html, Range nameRange, ReadOnlySpan<Range> openTags,
        ref int openCount)
    {
        openCount--;

        return html[nameRange].Equals(html[openTags[openCount]], StringComparison.OrdinalIgnoreCase) &&
               html[nameRange.End.Value..].StartsWith('>');
    }

    // Moves the position to the end of the start tag.
    private static bool TryOpenTag(ReadOnlySpan<char> html, Range nameRange, Span<Range> openTags, ref int openCount,
        ref int position)
    {
        var attributesLength = GetAttributesLength(html[position..]);
        if (attributesLength == 0)
        {
            return false;
        }

        position += attributesLength;
        var name = html[nameRange];
        if (IsTag(name, "br") || IsTag(name, "img"))
        {
            return true;
        }

        if (openCount == MaxNesting || !CanOpenInside(name, openCount))
        {
            return false;
        }

        openTags[openCount++] = nameRange;

        return true;
    }

    // A nested link closes the one around it, which reopens the tags between them.
    private static bool CanOpenInside(ReadOnlySpan<char> name, int openCount) =>
        IsTag(name, "a") || IsTag(name, "nobr")
            ? openCount == 0
            : IsFormattingTag(name) || IsTag(name, "span");

    private static int GetNameLength(ReadOnlySpan<char> html)
    {
        var length = 0;
        while (length < html.Length && char.IsAsciiLetterOrDigit(html[length]))
        {
            length++;
        }

        return length;
    }

    // Gets the length of the rest of a start tag, after its name, or zero if it has a form that is not recognised.
    private static int GetAttributesLength(ReadOnlySpan<char> html)
    {
        var position = 0;
        while (true)
        {
            var whitespace = GetWhitespaceLength(html[position..]);
            position += whitespace;
            var rest = html[position..];
            if (rest.StartsWith('>'))
            {
                return position + 1;
            }

            if (rest.StartsWith("/>"))
            {
                return position + 2;
            }

            var attributeLength = whitespace == 0 ? 0 : GetAttributeLength(rest);
            if (attributeLength == 0)
            {
                return 0;
            }

            position += attributeLength;
        }
    }

    private static int GetWhitespaceLength(ReadOnlySpan<char> html)
    {
        var length = html.IndexOfAnyExcept(" \t\r\n");

        return length < 0 ? html.Length : length;
    }

    // Gets the length of an attribute and its value, or zero if either has a form that is not recognised.
    private static int GetAttributeLength(ReadOnlySpan<char> html)
    {
        var nameLength = html.IndexOfAnyExcept(AttributeNameCharacters);
        if (nameLength <= 0 || html[nameLength] != '=')
        {
            return Math.Max(0, nameLength);
        }

        var valueStart = nameLength + 1;
        var value = html[valueStart..];
        if (!value.StartsWith('"') && !value.StartsWith('\''))
        {
            var unquotedLength = value.IndexOfAny(UnquotedValueTerminators);

            return unquotedLength > 0 ? valueStart + unquotedLength : 0;
        }

        var valueLength = value[1..].IndexOfAny(value[0], '<');

        return valueLength >= 0 && value[valueLength + 1] == value[0] ? valueStart + valueLength + 2 : 0;
    }

    private static bool IsFormattingTag(ReadOnlySpan<char> name) =>
        name.Length switch
        {
            1 => IsTag(name, "a") || IsTag(name, "b") || IsTag(name, "i") || IsTag(name, "s") || IsTag(name, "u"),
            2 => IsTag(name, "em") || IsTag(name, "tt"),
            3 => IsTag(name, "big"),
            4 => IsTag(name, "code") || IsTag(name, "font") || IsTag(name, "nobr"),
            5 => IsTag(name, "small"),
            6 => IsTag(name, "strong") || IsTag(name, "strike"),
            _ => false
        };

    private static bool IsTag(ReadOnlySpan<char> name, string tag) =>
        name.Equals(tag, StringComparison.OrdinalIgnoreCase);
}
