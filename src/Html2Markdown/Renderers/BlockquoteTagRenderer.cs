namespace Html2Markdown.Renderers;

/// <summary>
/// Renders a blockquote (&gt;blockquote&gt;) HTML element to Markdown.
/// </summary>
public sealed class BlockquoteTagRenderer : AbstractRenderer, IHtmlTagRenderer
{
    /// <inheritdoc/>
    public string TagName => "blockquote";

    // A blockquote renders its first paragraph up to three times, so without reuse each blockquote nested inside that
    // paragraph would triple the work.
    /// <inheritdoc/>
    public string Render(IElement element, HtmlTagRenderingContext context) =>
        context.RenderOnce(element, () => RenderBlockquote(element, context));

    private static string RenderBlockquote(IElement element, HtmlTagRenderingContext context)
    {
        var paragraph = element.Children.FirstOrDefault(child => child.LocalName == "p");
        if (paragraph is not null)
        {
            var paragraphContent = RenderBlockquoteChildren(paragraph, context)
                .Trim();
            var parts = paragraphContent.Split(["  \r\n", "  \n"], StringSplitOptions.None);
            if (parts.Length > 2)
            {
                return MarkdownFormatting.Block(string.Join(
                    Environment.NewLine,
                    paragraphContent
                        .Split(["\r\n", "\n"], StringSplitOptions.None)
                        .Select(line => $"> {line.TrimStart()}")));
            }

            paragraphContent = context.RenderChildren(paragraph)
                .Trim();
            parts = paragraphContent.Split(["  \r\n", "  \n"], StringSplitOptions.None);
            if (parts.Length == 2)
            {
                return MarkdownFormatting.Block(
                    $"> {parts[1].Trim()}{Environment.NewLine}> {Environment.NewLine}{Environment.NewLine}> {parts[0].Trim()}");
            }
        }

        var content = context.RenderChildren(element)
            .Trim();
        var quote = string.Join(
            Environment.NewLine,
            content.Split(["\r\n", "\n"], StringSplitOptions.None)
                .Select(line => $"> {line.TrimEnd()}"));

        return MarkdownFormatting.Block(quote);
    }
    
    private static string RenderBlockquoteChildren(INode parent, HtmlTagRenderingContext context)
    {
        StringBuilder builder = new();
        foreach (var child in parent.ChildNodes)
        {
            builder.Append(RenderBlockquoteInline(child, context));
        }

        return builder.ToString();
    }
    
    private static string RenderBlockquoteInline(INode node, HtmlTagRenderingContext context)
    {
        return node switch
        {
            IText text => text.Data,
            IElement {LocalName: "em" or "i"} element => RenderBlockquoteInlineWrapped(element, context, "_"),
            IElement {LocalName: "strong" or "b"} element => RenderBlockquoteInlineWrapped(element, context, "**"),
            IElement {LocalName: "br"} => RenderLineBreak(),
            IElement element => context.RenderWithDefaultContext(element),
            _ => string.Empty
        };
    }

    // Inline tags are rendered directly rather than through the renderer, so each descent must be counted here to stop
    // deeply nested inline tags from bypassing the nesting depth limit.
    private static string RenderBlockquoteInlineWrapped(IElement element, HtmlTagRenderingContext context,
        string marker)
    {
        using var nesting = context.EnterNestedElement();

        return MarkdownFormatting.Wrap(RenderBlockquoteChildren(element, context), marker);
    }
}