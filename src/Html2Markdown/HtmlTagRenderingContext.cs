using Html2Markdown.Renderers;

namespace Html2Markdown;

/// <summary>
/// Provides rendering helpers for custom HTML tag renderers.
/// </summary>
public sealed class HtmlTagRenderingContext
{
    private readonly MarkdownRenderer _renderer;
    private readonly ConversionContext _context;

    internal HtmlTagRenderingContext(MarkdownRenderer renderer, ConversionContext context)
    {
        _renderer = renderer;
        _context = context;
    }

    /// <summary>
    /// Renders all child nodes of the supplied parent node using the active renderer set.
    /// </summary>
    /// <param name="parent">The parent node whose children should be rendered.</param>
    /// <returns>The Markdown representation of the parent node's children.</returns>
    public string RenderChildren(INode parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return _renderer.RenderChildren(parent, _context);
    }

    /// <summary>
    /// Renders a node using the active renderer set.
    /// </summary>
    /// <param name="node">The node to render.</param>
    /// <returns>The Markdown representation of the node.</returns>
    public string Render(INode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return _renderer.Render(node, _context);
    }

    internal bool IsInList => _context.IsInList;

    internal int ListDepth => _context.ListDepth;

    internal string ListType => _context.ListType;

    internal int OrderedListIndex => _context.OrderedListIndex;

    internal HtmlTagRenderingContext EnterList(string listType) =>
        new(_renderer, _context.EnterList(listType));

    internal HtmlTagRenderingContext WithOrderedListIndex(int index) =>
        new(_renderer, _context.WithOrderedListIndex(index));

    internal MarkdownRenderer.NestingScope EnterNestedElement() => _renderer.EnterNestedElement();

    internal long RemainingAddedTableCells => _renderer.RemainingAddedTableCells;

    internal void UseAddedTableCells(long count) => _renderer.UseAddedTableCells(count);

    internal int Depth => _renderer.Depth;

    internal void UseNestedText(long count) => _renderer.UseNestedText(count);

    internal string RenderOnce(IElement element, Func<string> render) =>
        _renderer.RenderOnce(element, _context, render);

    internal string RenderWithDefaultContext(INode node) =>
        _renderer.Render(node, ConversionContext.Default);

    internal string RenderChildrenWithDefaultContext(INode parent) =>
        _renderer.RenderChildren(parent, ConversionContext.Default);
}
