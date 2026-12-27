using System.IO;

namespace Html2Markdown;

/// <summary>
/// An HTML to Markdown converter.
/// </summary>
public class Converter
{
    private readonly IReadOnlyCollection<IHtmlTagRenderer> _tagRenderers;
    private readonly bool _convertTables;
    private readonly int _maxDepth;
    private readonly int _maxAddedTableCells;

    /// <summary>
    /// Initialises a new instance of the <see cref="Converter"/> class.
    /// </summary>
    /// <param name="options">The options used to configure conversion.</param>
    public Converter(Action<ConverterOptions>? options = null)
    {
        var converterOptions = new ConverterOptions();
        options?.Invoke(converterOptions);

        _tagRenderers = [.. converterOptions.TagRenderers];
        if (_tagRenderers.Any(renderer => renderer is null))
        {
            throw new ArgumentException("Tag renderers cannot contain null.", nameof(options));
        }

        if (_tagRenderers.Any(renderer => string.IsNullOrWhiteSpace(renderer.TagName)))
        {
            throw new ArgumentException("Tag renderer names cannot be empty.", nameof(options));
        }

        if (converterOptions.MaxDepth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), converterOptions.MaxDepth,
                $"{nameof(ConverterOptions.MaxDepth)} must be greater than zero.");
        }

        if (converterOptions.MaxAddedTableCells is < 0 or > ConverterOptions.MaxAddedTableCellsLimit)
        {
            throw new ArgumentOutOfRangeException(nameof(options), converterOptions.MaxAddedTableCells,
                $"{nameof(ConverterOptions.MaxAddedTableCells)} must be between 0 and {ConverterOptions.MaxAddedTableCellsLimit}.");
        }

        _convertTables = converterOptions.ConvertTables;
        _maxDepth = converterOptions.MaxDepth;
        _maxAddedTableCells = converterOptions.MaxAddedTableCells;
    }

	/// <summary>
	/// Converts HTML contained in a file to a Markdown string
	/// </summary>
	/// <param name="path">The path to the file which is being converted</param>
	/// <returns>A Markdown representation of the passed in HTML</returns>
	/// <exception cref="HtmlNestingTooDeepException">The HTML is nested more deeply than <see cref="ConverterOptions.MaxDepth"/> allows, or its nested content produces too much text.</exception>
	public string ConvertFile(string path)
	{
		using var stream = new FileStream(path, FileMode.Open);
		using var reader = new StreamReader(stream);
		var html = reader.ReadToEnd();
		html = StandardiseWhitespace(html);
		return Convert(html);
	}

	/// <summary>
	/// Converts an HTML string to a Markdown string
	/// </summary>
	/// <param name="html">The HTML string you wish to convert</param>
	/// <returns>A Markdown representation of the passed in HTML</returns>
	/// <exception cref="HtmlNestingTooDeepException">The HTML is nested more deeply than <see cref="ConverterOptions.MaxDepth"/> allows, or its nested content produces too much text.</exception>
	public string Convert(string html)
	{
        ArgumentNullException.ThrowIfNull(html);

		return HtmlToMarkdownConverter.Convert(html, _tagRenderers, _convertTables, _maxDepth, _maxAddedTableCells);
	}

    private static string StandardiseWhitespace(string html)
    {
        var newLine = Environment.NewLine;
        var builder = new StringBuilder(html.Length);

        var i = 0;
        while (i < html.Length)
        {
            var current = html[i];
            switch (current)
            {
                case '\r' when i + 1 < html.Length && html[i + 1] == '\n':
                    builder.Append(newLine);
                    i++;
                    break;
                case '\r':
                case '\n':
                    builder.Append(newLine);
                    break;
                default:
                    builder.Append(current);
                    break;
            }

            i++;
        }

        return builder.ToString();
    }
}