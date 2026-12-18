using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Html2Markdown.Observability;
using Html2Markdown.Renderers.Utils;

namespace Html2Markdown.Renderers;

internal sealed class MarkdownRenderer
{
    private static readonly FrozenDictionary<string, IHtmlTagRenderer> DefaultTagRenderers = BuildDefaults(false);

    private static readonly FrozenDictionary<string, IHtmlTagRenderer> DefaultTagRenderersWithTables =
        BuildDefaults(true);

    private readonly IReadOnlyDictionary<string, IHtmlTagRenderer> _tagRenderers;
    private readonly int _maxDepth;
    private int _depth;

    internal MarkdownRenderer(IEnumerable<IHtmlTagRenderer> customTagRenderers, bool convertTables, int maxDepth)
    {
        ArgumentNullException.ThrowIfNull(customTagRenderers);

        _maxDepth = maxDepth;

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

        return new NestingScope(this);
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