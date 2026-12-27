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
        ListWriter writer = new(context);
        WriteList(writer, element, context);

        return writer.ToString();
    }

    private static void WriteList(ListWriter writer, IElement element, HtmlTagRenderingContext context)
    {
        var items = element.Children.Where(child => child.LocalName == "li")
            .ToList();
        if (items.Count == 0)
        {
            foreach (var child in GetNestedLists(element))
            {
                WriteNestedList(writer, child, context);
            }

            return;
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
        writer.AppendLineBreaks(2);
        var start = writer.GetPosition();
        foreach (var (item, content) in items.Zip(contents))
        {
            using var nesting = context.EnterNestedElement();
            WriteListItem(writer, item, listContext, ResolveItemContext(item, listContext), content);
            listContext = listContext.WithOrderedListIndex(listContext.OrderedListIndex + 1);
        }

        writer.TrimLineBreaks(start);
        if (!context.IsInList)
        {
            writer.AppendLineBreaks(2);
        }
    }

    private static IEnumerable<IElement> GetNestedLists(IElement element) =>
        element.Children.Where(child => child.LocalName is "ul" or "ol");

    private static bool ShouldRenderAsCompatibilityMixedList(IElement element, HtmlTagRenderingContext context,
        List<IElement> items, List<string> contents)
    {
        return !context.IsInList
               && element.LocalName == "ol"
               && items.Where((item, index) => GetNestedLists(item).Any() &&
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
        ListWriter writer = new(context);
        WriteListItem(writer, element, context, itemContext, RenderListItemContent(element, itemContext));

        return writer.ToString();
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

    private static void WriteListItem(ListWriter writer, IElement element, HtmlTagRenderingContext context,
        HtmlTagRenderingContext itemContext, string content)
    {
        var prefix = context.ListType == "ol" ? $"{itemContext.OrderedListIndex}.  " : "*   ";
        var item = MarkdownFormatting.CollapseWhitespace(content)
            .Trim();
        var nestedLists = GetNestedLists(element)
            .ToList();
        switch (item.Length)
        {
            case 0 when nestedLists.Count == 0:
                return;
            case 0 when context.ListDepth == 1 && nestedLists.Count == 1:
                WriteEmptyTopLevelListItemWithNestedList(writer, nestedLists[0], context);
                return;
        }

        var start = writer.GetPosition();
        if (item.Length > 0)
        {
            // A list item can be outside any list, in which case the list depth is zero.
            writer.AppendIndentation(Math.Max(0, context.ListDepth - 1) * 4);
            writer.Append(prefix);
            writer.Append(item);
        }

        foreach (var nestedList in nestedLists)
        {
            var nestedStart = writer.GetPosition();
            WriteNestedList(writer, nestedList, context);
            writer.TrimLineBreaks(nestedStart);
        }

        if (writer.HasTextSince(start))
        {
            writer.AppendLineBreaks(1);
        }
    }

    // Nested lists and list items are rendered directly rather than through the renderer, so each descent must be
    // counted here to stop deeply nested lists from bypassing the nesting depth limit.
    private static void WriteNestedList(ListWriter writer, IElement list, HtmlTagRenderingContext context)
    {
        using var nesting = context.EnterNestedElement();

        WriteList(writer, list, context);
    }

    private static void WriteEmptyTopLevelListItemWithNestedList(ListWriter writer, IElement nestedList,
        HtmlTagRenderingContext context)
    {
        var items = nestedList.Children.Where(child => child.LocalName == "li")
            .Select(child => MarkdownFormatting.CollapseWhitespace(
                    context.RenderChildrenWithDefaultContext(child))
                .Trim())
            .Where(content => content.Length > 0)
            .ToList();
        for (var index = 0; index < items.Count; index++)
        {
            writer.Append(index == 0 ? "*   1.  " : $"    {index + 1}.  ");
            writer.Append(items[index]);
            writer.AppendLineBreaks(1);
        }
    }

    // Nested lists are all written to the writer of the outermost one. Returning the text of each list to the one around it
    // would copy the innermost items again at every level.
    // Line breaks are held back until more text follows, so that trailing ones can be dropped without changing the text
    // that is already written. Shortening a large StringBuilder can copy all of it.
    private sealed class ListWriter(HtmlTagRenderingContext context)
    {
        private readonly StringBuilder _builder = new();
        private readonly int _outerDepth = context.Depth;
        private int _pendingLineBreaks;

        internal Position GetPosition() => new(_builder.Length, _pendingLineBreaks);

        internal bool HasTextSince(Position position) => _builder.Length > position.Length;

        internal void Append(string text)
        {
            WritePendingLineBreaks();
            _builder.Append(text);
        }

        // Indentation can be hundreds of times longer than the HTML of an item. Every element around the outermost list
        // copies it again, so it counts once for each of them.
        internal void AppendIndentation(int count)
        {
            context.UseNestedText((long) count * _outerDepth);
            WritePendingLineBreaks();
            _builder.Append(' ', count);
        }

        internal void AppendLineBreaks(int count) => _pendingLineBreaks += count;

        // Drops the line breaks at the end of the text that was written since the position. If there is no such text, only
        // the line breaks that were already there remain.
        internal void TrimLineBreaks(Position position) =>
            _pendingLineBreaks = HasTextSince(position) ? 0 : position.PendingLineBreaks;

        public override string ToString()
        {
            WritePendingLineBreaks();

            return _builder.ToString();
        }

        private void WritePendingLineBreaks()
        {
            for (; _pendingLineBreaks > 0; _pendingLineBreaks--)
            {
                _builder.Append(Environment.NewLine);
            }
        }

        internal readonly record struct Position(int Length, int PendingLineBreaks);
    }
}