using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Html2Markdown.Observability;
using Html2Markdown.Renderers.Utils;

namespace Html2Markdown.Renderers;

internal sealed class MarkdownRenderer
{
    /// <summary>
    /// The number of characters that nested content may take up in any conversion, however short its HTML is.
    /// </summary>
    internal const long DefaultMaxNestedText = 50_000_000;

    private const long NestedTextPerHtmlCharacter = 30;

    private static readonly FrozenDictionary<string, IHtmlTagRenderer> DefaultTagRenderers = BuildDefaults(false);

    private static readonly FrozenDictionary<string, IHtmlTagRenderer> DefaultTagRenderersWithTables =
        BuildDefaults(true);

    private readonly IReadOnlyDictionary<string, IHtmlTagRenderer> _tagRenderers;
    private readonly int _maxDepth;
    private readonly Dictionary<(IElement Element, ConversionContext Context), RenderedElement> _renderedElements = [];
    private int _depth;
    private int _peakDepth;
    private long _remainingNestedText;

    internal MarkdownRenderer(IEnumerable<IHtmlTagRenderer> customTagRenderers, bool convertTables, int maxDepth,
        int maxAddedTableCells, long maxNestedText = DefaultMaxNestedText)
    {
        ArgumentNullException.ThrowIfNull(customTagRenderers);

        _maxDepth = maxDepth;
        RemainingAddedTableCells = maxAddedTableCells;
        _remainingNestedText = maxNestedText;

        var defaults = convertTables ? DefaultTagRenderersWithTables : DefaultTagRenderers;
        Dictionary<string, IHtmlTagRenderer>? overriddenTagRenderers = null;

        foreach (var renderer in customTagRenderers)
        {
            ArgumentNullException.ThrowIfNull(renderer);

            if (string.IsNullOrWhiteSpace(renderer.TagName))
            {
                throw new ArgumentException("Tag renderer names cannot be empty.", nameof(customTagRenderers));
            }

            overriddenTagRenderers ??= new Dictionary<string, IHtmlTagRenderer>(
                defaults,
                StringComparer.OrdinalIgnoreCase);
            overriddenTagRenderers[renderer.TagName] = renderer;
        }

        _tagRenderers = overriddenTagRenderers ?? (IReadOnlyDictionary<string, IHtmlTagRenderer>) defaults;
    }

    // Spans and uneven rows let a few bytes of HTML describe an enormous table, so the cells that a conversion adds to
    // its tables are limited. The allowance is shared, as otherwise many small tables would multiply it.
    /// <summary>
    /// Gets the number of cells, beyond those in the HTML, that tables may still add during this conversion.
    /// </summary>
    internal long RemainingAddedTableCells { get; private set; }

    /// <summary>
    /// Deducts the cells that a converted table added from <see cref="RemainingAddedTableCells"/>.
    /// </summary>
    internal void UseAddedTableCells(long count) => RemainingAddedTableCells -= count;

    /// <summary>
    /// Gets the number of characters that nested content may take up in a conversion of HTML with the supplied length. It
    /// grows with the HTML so that large documents with ordinary nesting are still converted.
    /// </summary>
    internal static long GetMaxNestedText(int htmlLength) =>
        Math.Max(DefaultMaxNestedText, htmlLength * NestedTextPerHtmlCharacter);

    /// <summary>
    /// Gets the number of elements that are currently being rendered inside one another.
    /// </summary>
    internal int Depth => _depth;

    /// <summary>
    /// Deducts characters that exist only because content is nested, such as repeated quotes and indentation, from the
    /// number that the conversion may use.
    /// </summary>
    /// <exception cref="HtmlNestingTooDeepException">The nested content takes up too many characters.</exception>
    internal void UseNestedText(long count)
    {
        _remainingNestedText -= count;
        ThrowIfTooMuchNestedText();
    }

    private static FrozenDictionary<string, IHtmlTagRenderer> BuildDefaults(bool convertTables)
    {
        var renderers = HtmlTagRenderers.Defaults.ToDictionary(
            renderer => renderer.TagName,
            StringComparer.OrdinalIgnoreCase);

        if (convertTables)
        {
            renderers["table"] = new MarkdownTableTagRenderer();
        }

        return renderers.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    internal string RenderChildren(INode parent, ConversionContext context)
    {
        var builder = StringBuilderPool.Rent();
        foreach (var child in parent.ChildNodes)
        {
            builder.Append(Render(child, context));
        }

        return StringBuilderPool.ReturnAndToString(builder);
    }

    internal string Render(INode node, ConversionContext context)
    {
        return node switch
        {
            IText text => text.Data,
            IElement element => RenderElement(element, context),
            _ => string.Empty
        };
    }

    /// <summary>
    /// Records that rendering has descended one element deeper, and fails with a catchable exception rather than
    /// overflowing the stack when the configured maximum depth, or the available stack space, is exhausted.
    /// Dispose the returned scope when the element has been rendered.
    /// </summary>
    internal NestingScope EnterNestedElement()
    {
        if (_depth >= _maxDepth)
        {
            throw new HtmlNestingTooDeepException(_maxDepth);
        }

        RuntimeHelpers.EnsureSufficientExecutionStack();
        _depth++;
        _peakDepth = Math.Max(_peakDepth, _depth);

        return new NestingScope(this);
    }

    /// <summary>
    /// Renders an element with the supplied delegate, or reuses the result when the element has already been rendered in
    /// an equal context. Renderers that need the same content more than once use this to stop the work from multiplying
    /// with every level of nesting.
    /// </summary>
    /// <remarks>
    /// The same element can be reached at different depths, so the result is only reused when its descendants still fit
    /// within the maximum depth. Otherwise it is rendered again, and fails where it would have failed without the reuse.
    /// <para>
    /// Results are retained until the conversion ends, and each one contains those of the elements nested inside it. The
    /// characters they may take up are limited, as otherwise a few kilobytes of nested HTML could retain gigabytes.
    /// </para>
    /// </remarks>
    /// <exception cref="HtmlNestingTooDeepException">The nested content takes up too many characters.</exception>
    internal string RenderOnce(IElement element, ConversionContext context, Func<string> render)
    {
        var key = (element, context);
        if (_renderedElements.TryGetValue(key, out var rendered) && _depth + rendered.Height <= _maxDepth)
        {
            _peakDepth = Math.Max(_peakDepth, _depth + rendered.Height);

            return rendered.Markdown;
        }

        // A custom renderer can catch the exception and carry on, which must not repeat work that can no longer be reused.
        ThrowIfTooMuchNestedText();

        var outerPeakDepth = _peakDepth;
        _peakDepth = _depth;
        try
        {
            var markdown = render();
            UseNestedText(markdown.Length);
            _renderedElements[key] = new RenderedElement(markdown, _peakDepth - _depth);

            return markdown;
        }
        finally
        {
            _peakDepth = Math.Max(outerPeakDepth, _peakDepth);
        }
    }

    private void ThrowIfTooMuchNestedText()
    {
        if (_remainingNestedText < 0)
        {
            throw HtmlNestingTooDeepException.ForTooMuchText(_maxDepth);
        }
    }

    private string RenderElement(IElement element, ConversionContext context)
    {
        using var nesting = EnterNestedElement();
        ActivityConfig.RenderedElementsCounter.Add(1, new KeyValuePair<string, object?>("tag", element.LocalName));
        using var activity = ActivityConfig.ActivitySource.StartActivity($"Render {element.LocalName}");

        return _tagRenderers.TryGetValue(element.LocalName, out var renderer)
            ? renderer.Render(element, new HtmlTagRenderingContext(this, context))
            : RenderChildren(element, context);
    }

    // Height is the number of levels that rendering descended below the element.
    private readonly record struct RenderedElement(string Markdown, int Height);

    internal readonly ref struct NestingScope
    {
        private readonly MarkdownRenderer _renderer;

        internal NestingScope(MarkdownRenderer renderer)
        {
            _renderer = renderer;
        }

        public void Dispose() => _renderer._depth--;
    }
}