namespace Html2Markdown.Renderers;

/// <summary>
/// Renders HTML table elements into Markdown table syntax.
/// </summary>
public sealed class MarkdownTableTagRenderer : IHtmlTagRenderer
{
    private static readonly string Empty = new('\0', 0);

    /// <inheritdoc/>
    public string TagName => "table";

    /// <inheritdoc/>
    public string Render(IElement element, HtmlTagRenderingContext context)
    {
        var rows = GetOwnRows(element);
        return rows.Count switch
        {
            0 => RenderCaption(element, context) ?? string.Empty,
            _ => RenderRows(element, context, rows)
        };
    }

    private static string RenderRows(IElement element, HtmlTagRenderingContext context, List<IElement> rows)
    {
        var header = FindHeader(rows);
        var renderedRows = Enumerable.Range(0, rows.Count + GetSyntheticHeaderRowCount(header))
            .Select(_ => new List<string?>())
            .ToList();
        var alignments = new List<string>();

        foreach (var (row, rowIndex) in rows.Select((row, index) => (row, index)))
        {
            var cells = row.Children
                .Where(cell => cell.LocalName is "th" or "td")
                .Select(cell => RenderCell(cell, context))
                .ToList();
            if (cells.Any(cell => cell is null))
            {
                return element.OuterHtml;
            }

            AddRow(
                renderedRows,
                cells.Select(cell => cell!)
                    .ToList(),
                alignments,
                rowIndex + (header is null ? 1 : 0),
                row == header || (header is null && row == rows[0]));
        }

        var columnCount = renderedRows.Max(row => row.Count);
        if (columnCount == 0)
        {
            return RenderCaption(element, context) ?? string.Empty;
        }

        foreach (var row in renderedRows)
        {
            row.AddRange(Enumerable.Repeat(Empty, columnCount - row.Count));
        }

        alignments.AddRange(Enumerable.Repeat(Empty, columnCount - alignments.Count));

        var table = string.Join(
            Environment.NewLine,
            [
                RenderRow(renderedRows[0]), RenderSeparator(alignments, columnCount), .. renderedRows.Skip(1)
                    .Select(RenderRow)
            ]);
        var content = string.Join(
            $"{Environment.NewLine}{Environment.NewLine}",
            new[] {table, RenderCaption(element, context)}
                .Where(part => part is not null));

        return MarkdownFormatting.Block(content);
    }

    private static TableCell? RenderCell(IElement element, HtmlTagRenderingContext context)
    {
        var content = context.RenderChildren(element)
            .Trim();
        if (content.Contains('\n'))
        {
            return null;
        }

        return new TableCell(
            MarkdownFormatting.CollapseWhitespace(content)
                .Replace("|", "\\|"),
            GetSpan(element, "colspan"),
            GetSpan(element, "rowspan"),
            element.GetAttribute("align") ?? Empty);
    }

    private static void AddRow(
        List<List<string?>> rows,
        IReadOnlyCollection<TableCell> cells,
        List<string> alignments,
        int rowIndex,
        bool collectAlignments)
    {
        foreach (var cell in cells)
        {
            var columnIndex = FindAvailableColumnIndex(rows[rowIndex]);

            SetCell(rows, rowIndex, columnIndex, cell.Content);
            if (collectAlignments)
            {
                EnsureAlignment(alignments, columnIndex);
                alignments[columnIndex] = cell.Alignment;
            }

            for (var rowOffset = 0; rowOffset < cell.RowSpan; rowOffset++)
            {
                for (var columnOffset = 0; columnOffset < cell.ColumnSpan; columnOffset++)
                {
                    if (rowOffset != 0 || columnOffset != 0)
                    {
                        SetCell(rows, rowIndex + rowOffset, columnIndex + columnOffset, string.Empty);
                    }
                }
            }

        }
    }

    private static string? RenderCaption(IElement table, HtmlTagRenderingContext context)
    {
        var caption = table.Children.FirstOrDefault(child => child.LocalName == "caption");
        return caption is null
            ? null
            : MarkdownFormatting.CollapseWhitespace(context.RenderChildren(caption));
    }

    private static string RenderRow(IEnumerable<string?> cells) =>
        $"| {string.Join(" | ", cells.Select(cell => cell ?? Empty))} |";

    private static string RenderSeparator(IReadOnlyList<string> alignments, int columnCount) =>
        $"| {string.Join(" | ", Enumerable.Range(0, columnCount).Select(index => RenderAlignment(alignments[index])))} |";

    private static string RenderAlignment(string alignment) =>
        alignment.ToLowerInvariant() switch
        {
            "left" => ":---",
            "center" => ":--:",
            "right" => "---:",
            _ => "---"
        };

    private static int GetSpan(IElement element, string attributeName)
    {
        return int.TryParse(element.GetAttribute(attributeName), out var span)
            ? Math.Max(span, 1)
            : 1;
    }

    private static void SetCell(List<List<string?>> rows, int rowIndex, int columnIndex, string content)
    {
        EnsureRow(rows, rowIndex);
        var cells = rows[rowIndex];
        if (cells.Count <= columnIndex)
        {
            cells.AddRange(Enumerable.Repeat<string?>(null, columnIndex - cells.Count + 1));
        }

        cells[columnIndex] = content;
    }

    private static void EnsureRow(List<List<string?>> rows, int rowIndex)
    {
        if (rows.Count <= rowIndex)
        {
            rows.AddRange(Enumerable.Range(rows.Count, rowIndex - rows.Count + 1)
                .Select(_ => new List<string?>()));
        }
    }

    private static void EnsureAlignment(List<string> alignments, int columnIndex)
    {
        if (alignments.Count <= columnIndex)
        {
            alignments.AddRange(Enumerable.Repeat(Empty, columnIndex - alignments.Count + 1));
        }
    }

    // Only the table's own rows are considered: rows of nested tables belong to the cell that contains them, and
    // searching the whole subtree would make each level of nesting process every row below it. The parser always
    // places rows within a row group, so rows are never direct children of the table.
    private static List<IElement> GetOwnRows(IElement table) =>
        table.Children
            .Where(child => child.LocalName is "thead" or "tbody" or "tfoot")
            .SelectMany(group => group.Children)
            .Where(row => row.LocalName == "tr")
            .ToList();

    private static IElement? FindHeader(IReadOnlyCollection<IElement> rows)
        => rows.Where(row => row.ParentElement!.LocalName == "thead")
            .Concat(rows.Where(row => row.Children.Any(cell => cell.LocalName == "th")))
            .FirstOrDefault();

    private static int FindAvailableColumnIndex(List<string?> cells)
    {
        return cells.TakeWhile(cell => cell is not null)
            .Count();
    }

    private static int GetSyntheticHeaderRowCount(IElement? header) =>
        header is null ? 1 : 0;

    private sealed record TableCell(string Content, int ColumnSpan, int RowSpan, string Alignment);
}