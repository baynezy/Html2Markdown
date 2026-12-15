namespace Html2Markdown;

/// <summary>
/// The exception that is thrown when the HTML being converted is nested more deeply than the converter allows.
/// </summary>
/// <remarks>
/// The maximum nesting depth is configured with <see cref="ConverterOptions.MaxDepth"/>. This exception is also thrown
/// when the current thread does not have enough stack space left to continue converting the document.
/// </remarks>
public sealed class HtmlNestingTooDeepException : InvalidOperationException
{
    /// <summary>
    /// Initialises a new instance of the <see cref="HtmlNestingTooDeepException"/> class.
    /// </summary>
    /// <param name="maxDepth">The maximum nesting depth that was exceeded.</param>
    public HtmlNestingTooDeepException(int maxDepth)
        : base(CreateMessage(maxDepth))
    {
        MaxDepth = maxDepth;
    }

    /// <summary>
    /// Initialises a new instance of the <see cref="HtmlNestingTooDeepException"/> class for a conversion that ran out
    /// of stack space before reaching the maximum nesting depth.
    /// </summary>
    /// <param name="maxDepth">The maximum nesting depth that was configured.</param>
    /// <param name="innerException">The exception that caused the conversion to stop.</param>
    public HtmlNestingTooDeepException(int maxDepth, Exception innerException)
        : base(CreateStackExhaustedMessage(maxDepth), innerException)
    {
        MaxDepth = maxDepth;
    }

    /// <summary>
    /// Gets the maximum nesting depth that was configured for the conversion.
    /// </summary>
    public int MaxDepth { get; }

    private static string CreateMessage(int maxDepth) =>
        $"The HTML exceeds the maximum supported nesting depth of {maxDepth}.";

    private static string CreateStackExhaustedMessage(int maxDepth) =>
        $"The HTML is nested too deeply to convert with the available stack space (maximum depth {maxDepth}).";
}
