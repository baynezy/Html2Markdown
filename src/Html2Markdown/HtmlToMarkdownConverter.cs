using AngleSharp.Html.Parser;
using Html2Markdown.Renderers;

namespace Html2Markdown;

internal static class HtmlToMarkdownConverter
{
    private static readonly HtmlParser Parser = new();

    private static readonly HtmlParser GuardedParser =
        new(new HtmlParserOptions {OnToken = ParserNestingGuard.OnToken});

    internal static string Convert(string html, IReadOnlyCollection<IHtmlTagRenderer> tagRenderers, bool convertTables,
        int maxDepth)
    {
        var document = Parse(html, maxDepth);
        var markdown = Render(document.Body, new MarkdownRenderer(tagRenderers, convertTables, maxDepth), maxDepth);

        return MarkdownFormatting.NormaliseBlockWhitespace(markdown)
            .Trim();
    }

    private static IDocument Parse(string html, int maxDepth)
    {
        if (!ParserNestingGuard.IsRequired(html, maxDepth))
        {
            return Parser.ParseDocument(html);
        }

        ParserNestingGuard.Begin(maxDepth);

        return GuardedParser.ParseDocument(html);
    }

    private static string Render(IElement body, MarkdownRenderer renderer, int maxDepth)
    {
        try
        {
            return renderer.RenderChildren(body, ConversionContext.Default);
        }
        catch (InsufficientExecutionStackException exception)
        {
            throw new HtmlNestingTooDeepException(maxDepth, exception);
        }
    }
}

internal sealed record ConversionContext(int ListDepth, string ListType, int OrderedListIndex)
{
    internal static ConversionContext Default { get; } = new(0, string.Empty, 1);

    internal bool IsInList => ListDepth > 0;

    internal ConversionContext EnterList(string listType) => new(ListDepth + 1, listType, 1);

    internal ConversionContext WithOrderedListIndex(int index) => this with {OrderedListIndex = index};
}