namespace Html2Markdown;

/// <summary>
/// Configures HTML to Markdown conversion.
/// </summary>
public sealed class ConverterOptions
{
    /// <summary>
    /// The default value of <see cref="MaxDepth"/>.
    /// </summary>
    public const int DefaultMaxDepth = 1000;

    /// <summary>
    /// Gets or sets the maximum depth to which HTML elements may be nested.
    /// </summary>
    /// <remarks>
    /// The default value is <see cref="DefaultMaxDepth"/>. Converting HTML that is nested more deeply throws an
    /// <see cref="HtmlNestingTooDeepException"/>, which protects the host process from running out of stack space when
    /// converting untrusted input. The value must be greater than zero.
    /// </remarks>
    public int MaxDepth { get; init; } = DefaultMaxDepth;

    /// <summary>
    /// Gets or sets a value indicating whether HTML tables are converted to GitHub-Flavoured Markdown tables.
    /// </summary>
    /// <remarks>
    /// The default value is <see langword="false"/>, which preserves tables as raw HTML.
    /// </remarks>
    public bool ConvertTables { get; init; }

    /// <summary>
    /// Gets the custom tag renderers to add to, or replace, the default renderer set.
    /// </summary>
    public ICollection<IHtmlTagRenderer> TagRenderers { get; } = new List<IHtmlTagRenderer>();
}
