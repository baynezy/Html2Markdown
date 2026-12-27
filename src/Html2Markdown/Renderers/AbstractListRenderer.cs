namespace Html2Markdown.Renderers;

/// <summary>
/// Base class for HTML tag renderers that handle list elements (ul, ol, li).
/// </summary>
public abstract class AbstractListRenderer : AbstractRenderer
{
    /// <summary>
    /// Renders a list element (ul or ol) to Markdown, handling nested lists and list items.
    /// </summary>
    /// <param name="element">The list element to render.</param>
    /// <param name="context">The rendering context.</param>
    /// <returns>The rendered Markdown string.</returns>
    protected static string RenderList(IElement element, HtmlTagRenderingContext context)
    {
        var items = element.Children.Where(child => child.LocalName == "li")
            .ToList();
        if (items.Count == 0)
        {
            return string.Concat(element.Children
                .Where(child => child.LocalName is "ul" or "ol")
                .Select(child => RenderNestedList(child, context)));
        }

        // Each item's content is rendered once and reused, both to decide whether a top-level ordered list must be
        // rendered as a compatibility mixed list and to produce the output. Rendering it separately for each would
        // repeat the work for every level of nesting below.
        var provisionalContext = context.EnterList(element.LocalName);
        var contents = new List<string>(items.Count);
        foreach (var item in items)
        {
            using var nesting = context.EnterNestedElement();
            contents.Add(RenderListItemContent(item, ResolveItemContext(item, provisionalContext)));
            provisionalContext = provisionalContext.WithOrderedListIndex(provisionalContext.OrderedListIndex + 1);
        }

        var listType = ShouldRenderAsCompatibilityMixedList(element, context, items, contents)
            ? "ul"
            : element.LocalName;
        var listContext = context.EnterList(listType);
        StringBuilder builder = new();
        foreach (var (item, content) in items.Zip(contents))
        {
            using var nesting = context.EnterNestedElement();
            builder.Append(ComposeListItem(item, listContext, ResolveItemContext(item, listContext), content));
            listContext = listContext.WithOrderedListIndex(listContext.OrderedListIndex + 1);
        }

        var list = builder.ToString()
            .TrimEnd();
        return context.IsInList
            ? Environment.NewLine + Environment.NewLine + list
            : MarkdownFormatting.Block(list);
    }

    private static bool ShouldRenderAsCompatibilityMixedList(IElement element, HtmlTagRenderingContext context,
        List<IElement> items, List<string> contents)
    {
        return !context.IsInList
               && element.LocalName == "ol"
               && items.Where((item, index) => item.Children.Any(child => child.LocalName is "ul" or "ol") &&
                                               string.IsNullOrWhiteSpace(contents[index]))
                   .Any();
    }

    /// <summary>
    /// Renders a list item (li) element to Markdown, handling nested lists and content.
    /// </summary>
    /// <param name="element">The list item element to render.</param>
    /// <param name="context">The rendering context.</param>
    /// <returns>The rendered Markdown string.</returns>
    protected static string RenderListItem(IElement element, HtmlTagRenderingContext context)
    {
        var itemContext = ResolveItemContext(element, context);

        return ComposeListItem(element, context, itemContext, RenderListItemContent(element, itemContext));
    }

    private static HtmlTagRenderingContext ResolveItemContext(IElement element, HtmlTagRenderingContext context) =>
        context.ListType == "ol" && int.TryParse(element.GetAttribute("value"), out var value)
            ? context.WithOrderedListIndex(value)
            : context;

    private static string RenderListItemContent(IElement element, HtmlTagRenderingContext itemContext)
    {
        StringBuilder content = new();
        foreach (var child in element.ChildNodes.Where(child => child is not IElement {LocalName: "ul" or "ol"}))
        {
            content.Append(itemContext.Render(child));
        }

        return content.ToString();
    }

    private static string ComposeListItem(IElement element, HtmlTagRenderingContext context,
        HtmlTagRenderingContext itemContext, string content)
    {
        var prefix = context.ListType == "ol" ? $"{itemContext.OrderedListIndex}.  " : "*   ";
        var item = MarkdownFormatting.CollapseWhitespace(content)
            .Trim();
        var nestedLists = element.Children.Where(child => child.LocalName is "ul" or "ol")
            .ToList();
        switch (item.Length)
        {
            case 0 when nestedLists.Count == 0:
                return string.Empty;
            case 0 when context.ListDepth == 1 && nestedLists.Count == 1:
                return RenderEmptyTopLevelListItemWithNestedList(nestedLists[0], context);
        }

        StringBuilder builder = new();
        if (item.Length > 0)
        {
            // A list item can be outside any list, in which case the list depth is zero.
            builder.Append(' ', Math.Max(0, context.ListDepth - 1) * 4);
            builder.Append(prefix);
            builder.Append(item);
        }

        foreach (var nested in nestedLists.Select(nestedList => RenderNestedList(nestedList, context)
                         .TrimEnd('\r', '\n'))
                     .Where(nested => nested.Length != 0))
        {
            builder.Append(nested);
        }

        return builder.Length == 0
            ? string.Empty
            : builder.Append(Environment.NewLine)
                .ToString();
    }

    // Nested lists and list items are rendered directly rather than through the renderer, so each descent must be
    // counted here to stop deeply nested lists from bypassing the nesting depth limit.
    private static string RenderNestedList(IElement list, HtmlTagRenderingContext context)
    {
        using var nesting = context.EnterNestedElement();

        return RenderList(list, context);
    }

    private static string RenderEmptyTopLevelListItemWithNestedList(IElement nestedList,
        HtmlTagRenderingContext context)
    {
        var items = nestedList.Children.Where(child => child.LocalName == "li")
            .Select(child => MarkdownFormatting.CollapseWhitespace(
                    context.RenderChildrenWithDefaultContext(child))
                .Trim())
            .Where(content => content.Length > 0)
            .ToList();
        if (items.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder builder = new();
        builder.Append("*   1.  ");
        builder.Append(items[0]);
        builder.Append(Environment.NewLine);
        for (var index = 1; index < items.Count; index++)
        {
            builder.Append("    ");
            builder.Append(index + 1);
            builder.Append(".  ");
            builder.Append(items[index]);
            builder.Append(Environment.NewLine);
        }

        return builder.ToString();
    }
}