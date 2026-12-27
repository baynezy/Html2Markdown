namespace Html2Markdown.Renderers;

/// <summary>
/// Renders HTML table elements into Markdown table syntax.
/// </summary>
public sealed class MarkdownTableTagRenderer : IHtmlTagRenderer
{
    private static readonly string Empty = new('\0', 0);

    /// <inheritdoc/>
    public string TagName => "table";

    // A blockquote can render the same table several times, which must only count once towards the added cells.
    /// <inheritdoc/>
    public string Render(IElement element, HtmlTagRenderingContext context) =>
        context.RenderOnce(element, () => RenderTable(element, context));

    private static string RenderTable(IElement element, HtmlTagRenderingContext context)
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
        var sourceRows = new List<List<TableCell>>(rows.Count);
        foreach (var row in rows)
        {
            var cells = row.Children
                .Where(cell => cell.LocalName is "th" or "td")
                .Select(cell => RenderCell(cell, context))
                .ToList();
            if (cells.Any(cell => cell is null))
            {
                return element.OuterHtml;
            }

            sourceRows.Add([.. cells.Select(cell => cell!)]);
        }

        var header = FindHeader(rows);
        var syntheticHeaderRowCount = GetSyntheticHeaderRowCount(header);
        var expansion = new TableExpansion(
            rows.Count,
            sourceRows.Sum(cells => cells.Count),
            context.RemainingAddedTableCells);
        var renderedRows = Enumerable.Range(0, rows.Count + syntheticHeaderRowCount)
            .Select(_ => new List<string?>())
            .ToList();
        var alignments = new List<string>();

        foreach (var (row, rowIndex) in rows.Select((row, index) => (row, index)))
        {
            var isWithinLimit = TryAddRow(
                renderedRows,
                sourceRows[rowIndex],
                alignments,
                expansion,
                rowIndex,
                syntheticHeaderRowCount,
                row == header || (header is null && row == rows[0]));
            if (!isWithinLimit)
            {
                return element.OuterHtml;
            }
        }

        context.UseAddedTableCells(expansion.AddedCells);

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

    private static bool TryAddRow(
        List<List<string?>> rows,
        List<TableCell> cells,
        List<string> alignments,
        TableExpansion expansion,
        int sourceRowIndex,
        int syntheticHeaderRowCount,
        bool collectAlignments)
    {
        var rowIndex = sourceRowIndex + syntheticHeaderRowCount;
        var columnIndex = 0;
        foreach (var cell in cells)
        {
            columnIndex = FindAvailableColumnIndex(rows[rowIndex], columnIndex);

            // This must come before the cell is added, as adding it is what uses the memory.
            if (!expansion.TryExpand(cell, sourceRowIndex, columnIndex))
            {
                return false;
            }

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

            // Everything up to the end of the span is now filled, so the next search does not repeat it.
            columnIndex += cell.ColumnSpan;
        }

        return true;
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

    private static int FindAvailableColumnIndex(List<string?> cells, int startIndex)
    {
        var index = cells.FindIndex(startIndex, cell => cell is null);

        return index == -1 ? cells.Count : index;
    }

    private static int GetSyntheticHeaderRowCount(IElement? header) =>
        header is null ? 1 : 0;

    private sealed record TableCell(string Content, int ColumnSpan, int RowSpan, string Alignment);

    /// <summary>
    /// Tracks how many cells a table needs beyond those in the HTML. The synthetic header row is not counted, as it adds
    /// no more than one row.
    /// </summary>
    private sealed class TableExpansion(long rowCount, long sourceCellCount, long maximumAddedCells)
    {
        private long _rowCount = rowCount;
        private long _columnCount;
        private long _coveredCells;

        // The size of the grid accounts for spans, padding, and the gaps before a cell that spans rows. Overlapping spans
        // take time without enlarging the grid, so the cells that spans cover are limited as well.
        internal long AddedCells => Math.Max(_rowCount * _columnCount - sourceCellCount, _coveredCells);

        internal bool TryExpand(TableCell cell, int rowIndex, int columnIndex)
        {
            _rowCount = Math.Max(_rowCount, (long) rowIndex + cell.RowSpan);
            _columnCount = Math.Max(_columnCount, (long) columnIndex + cell.ColumnSpan);
            _coveredCells += (long) cell.ColumnSpan * cell.RowSpan - 1;

            return AddedCells <= maximumAddedCells;
        }
    }
}