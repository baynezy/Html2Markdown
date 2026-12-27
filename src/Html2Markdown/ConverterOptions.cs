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
    public int MaxDepth { get; set; } = DefaultMaxDepth;

    /// <summary>
    /// Gets or sets a value indicating whether HTML tables are converted to GitHub-Flavoured Markdown tables.
    /// </summary>
    /// <remarks>
    /// The default value is <see langword="false"/>, which preserves tables as raw HTML.
    /// </remarks>
    public bool ConvertTables { get; set; }

    /// <summary>
    /// The default value of <see cref="MaxAddedTableCells"/>.
    /// </summary>
    public const int DefaultMaxAddedTableCells = 10_000;

    /// <summary>
    /// The highest value that <see cref="MaxAddedTableCells"/> accepts.
    /// </summary>
    public const int MaxAddedTableCellsLimit = 100_000;

    /// <summary>
    /// Gets or sets the maximum number of cells, beyond those in the HTML, that one conversion may add to its tables.
    /// </summary>
    /// <remarks>
    /// The default value is <see cref="DefaultMaxAddedTableCells"/>. Cells are added for spans, and for rows that are
    /// shorter than the widest one. The allowance is shared by all the tables in a conversion, and a table that needs
    /// more than remains of it is kept as raw HTML. This protects the host process from running out of memory when
    /// converting untrusted input, so raising the value increases the memory that such input can use. The value must be
    /// between zero, which only converts tables that need no added cells, and <see cref="MaxAddedTableCellsLimit"/>. It
    /// applies wherever tables are converted to Markdown, whether that is enabled with <see cref="ConvertTables"/> or by
    /// adding a <see cref="Renderers.MarkdownTableTagRenderer"/> to <see cref="TagRenderers"/>.
    /// </remarks>
    public int MaxAddedTableCells { get; set; } = DefaultMaxAddedTableCells;

    /// <summary>
    /// Gets the custom tag renderers to add to, or replace, the default renderer set.
    /// </summary>
    public ICollection<IHtmlTagRenderer> TagRenderers { get; } = new List<IHtmlTagRenderer>();
}
