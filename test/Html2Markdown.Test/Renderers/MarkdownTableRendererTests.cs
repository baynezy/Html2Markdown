using System;
using System.Diagnostics;
using System.Linq;
using Html2Markdown.Renderers;

namespace Html2Markdown.Test.Renderers;

public class MarkdownTableRendererTests
{
    [Fact]
    public void Convert_WhenTableConversionIsDisabled_ThenPreservesTheTableAsRawHtml()
    {
        // arrange
        Converter converter = new(options => options.ConvertTables = false);

        // act
        var markdown = converter.Convert("<table><tr><td>Cell</td></tr></table>");

        // assert
        markdown.Should()
            .Be("<table><tbody><tr><td>Cell</td></tr></tbody></table>");
    }

    [Fact]
    public void Convert_WhenTableConversionIsEnabled_ThenRendersAHeaderAndBodyAsAGfmTable()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <thead><tr><th>Name</th><th>City</th></tr></thead>
                                             <tbody><tr><td>Sam</td><td>London</td></tr></tbody>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Name | City |
                | --- | --- |
                | Sam | London |
                """));
    }

    [Fact]
    public void Convert_WhenTableHasNoHeader_ThenRendersAnEmptySyntheticHeader()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><td>A</td><td>B</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                |  |  |
                | --- | --- |
                | A | B |
                """));
    }

    [Fact]
    public void Convert_WhenHeaderCellsSpecifyAlignment_ThenRendersAlignedGfmSeparators()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <tr>
                                                 <th align="left">Left</th>
                                                 <th align="center">Centre</th>
                                                 <th align="right">Right</th>
                                             </tr>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Left | Centre | Right |
                | :--- | :--: | ---: |
                """));
    }

    [Fact]
    public void Convert_WhenCellsUseColumnAndRowSpans_ThenExpandsThemToEmptyCells()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <tr><th colspan="2">Header</th><th>Last</th></tr>
                                             <tr><td rowspan="2">Tall</td><td>Middle</td><td>End</td></tr>
                                             <tr><td>Next</td><td>Final</td></tr>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Header |  | Last |
                | --- | --- | --- |
                | Tall | Middle | End |
                |  | Next | Final |
                """));
    }

    [Fact]
    public void Convert_WhenARowSpanFillsTheNextRow_ThenAppendsCellsAfterTheSpannedColumns()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <tr><th colspan="2" rowspan="2">Spanning</th></tr>
                                             <tr><td>After span</td></tr>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Spanning |  |  |
                | --- | --- | --- |
                |  |  | After span |
                """));
    }

    [Fact]
    public void Convert_WhenARowSpanExtendsPastTheLastSourceRow_ThenAddsAnEmptyExpandedRow()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th rowspan=\"2\">Heading</th></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading |
                | --- |
                |  |
                """));
    }

    [Fact]
    public void Convert_WhenCellContainsInlineMarkdownAndPipe_ThenRendersAndEscapesTheCellContent()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th>Heading</th></tr><tr><td><strong>Bold</strong> | text</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading |
                | --- |
                | **Bold** \| text |
                """));
    }

    [Fact]
    public void Convert_WhenTableCannotBeRepresentedAsGfm_ThenPreservesRawHtml()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><td>First<br />Second</td></tr></table>");

        // assert
        markdown.Should()
            .Be("<table><tbody><tr><td>First<br>Second</td></tr></tbody></table>");
    }

    [Fact]
    public void Convert_WhenTableContainsANestedTable_ThenPreservesTheOuterTableAsRawHtml()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><td><table><tr><td>Nested</td></tr></table></td></tr></table>");

        // assert
        markdown.Should()
            .Be("<table><tbody><tr><td><table><tbody><tr><td>Nested</td></tr></tbody></table></td></tr></tbody></table>");
    }

    [Fact]
    public void Convert_WhenTheadAndHeaderCellsExistOutsideThead_ThenUsesTheadAsTheHeader()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <thead><tr><th>Preferred</th></tr></thead>
                                             <tbody><tr><th>Body heading</th></tr></tbody>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Preferred |
                | --- |
                | Body heading |
                """));
    }

    [Fact]
    public void Convert_WhenTheadContainsOnlyDataCells_ThenUsesItInsteadOfALaterHeaderCell()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <thead><tr><td>Preferred</td></tr></thead>
                                             <tbody><tr><th>Later heading</th></tr></tbody>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Preferred |
                | --- |
                | Later heading |
                """));
    }

    [Fact]
    public void Convert_WhenAHeaderRowContainsBothHeaderAndDataCells_ThenRecognisesItAsTheHeader()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th>Heading</th><td>Also heading</td></tr><tr><td>Value</td><td>Other value</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading | Also heading |
                | --- | --- |
                | Value | Other value |
                """));
    }

    [Fact]
    public void Convert_WhenAnyCellContainsMultilineContent_ThenPreservesTheTableAsRawHtml()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th>Heading</th><th>Other</th></tr><tr><td>Value</td><td>First<br />Second</td></tr></table>");

        // assert
        markdown.Should()
            .Be("<table><tbody><tr><th>Heading</th><th>Other</th></tr><tr><td>Value</td><td>First<br>Second</td></tr></tbody></table>");
    }

    [Fact]
    public void Convert_WhenASyntheticHeaderUsesAlignment_ThenUsesTheFirstRowAlignmentForTheSeparator()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><td align=\"left\">A</td><td align=\"center\">B</td><td align=\"right\">C</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                |  |  |  |
                | :--- | :--: | ---: |
                | A | B | C |
                """));
    }

    [Fact]
    public void Convert_WhenASyntheticHeaderHasMultipleRows_ThenUsesAlignmentOnlyFromTheFirstRow()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <tr><td align="left">First</td></tr>
                                             <tr><td align="right">Second</td></tr>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                |  |
                | :--- |
                | First |
                | Second |
                """));
    }

    [Fact]
    public void Convert_WhenBodyRowsAreWiderThanTheHeader_ThenPadsTheHeaderAndMissingAlignment()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th align=\"left\">Heading</th></tr><tr><td>First</td><td>Second</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading |  |
                | :--- | --- |
                | First | Second |
                """));
    }

    [Fact]
    public void Convert_WhenRowsAreUneven_ThenPadsShorterBodyRows()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th>One</th><th>Two</th></tr><tr><td>Only</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | One | Two |
                | --- | --- |
                | Only |  |
                """));
    }

    [Fact]
    public void Convert_WhenTableHasCaption_ThenRendersItAfterTheTable()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><caption>Summary</caption><tr><th>Heading</th></tr><tr><td>Value</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading |
                | --- |
                | Value |

                Summary
                """));
    }

    [Fact]
    public void Convert_WhenAnEmptyTableHasCaption_ThenRendersTheCaption()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><caption>Summary</caption></table>");

        // assert
        markdown.Should()
            .Be("Summary");
    }

    [Fact]
    public void Convert_WhenAnEmptyTableHasNoCaption_ThenRendersNothing()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table></table>");

        // assert
        markdown.Should()
            .BeEmpty();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    public void Convert_WhenSpanIsInvalid_ThenTreatsItAsOneCell(string span)
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert($"<table><tr><th colspan=\"{span}\">Heading</th></tr><tr><td>Value</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | Heading |
                | --- |
                | Value |
                """));
    }

    [Fact]
    public void Convert_WhenACustomTableRendererIsRegistered_ThenItOverridesTheOptInRenderer()
    {
        // arrange
        Converter converter = new(options =>
        {
            options.ConvertTables = true;
            options.TagRenderers.Add(new TableTagRenderer());
        });

        // act
        var markdown = converter.Convert("<table><tr><td>Cell</td></tr></table>");

        // assert
        markdown.Should()
            .Be("<table><tbody><tr><td>Cell</td></tr></tbody></table>");
    }

    [Fact]
    public void Convert_WhenTableContainsANestedTable_ThenNestedRowsAreNotTreatedAsOuterRows()
    {
        // arrange
        var converter = CreateTableConverter();
        const string nested = "<table><tbody><tr><th>Inner</th><td>a<br>b</td></tr></tbody></table>";

        // act
        var markdown = converter.Convert($"<table><tr><td>A</td><td>{nested}</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings($"""
                |  |  |
                | --- | --- |
                | A | {nested} |
                """));
    }

    [Fact]
    public void Convert_WhenNestedTableHasAThead_ThenOuterHeaderIsNotTakenFromIt()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert(
            "<table><tr><td>A</td><td>B</td></tr><tr><td><table><thead><tr></tr></thead></table></td><td>C</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                |  |  |
                | --- | --- |
                | A | B |
                |  | C |
                """));
    }

    [Fact]
    public void Convert_WhenTableHasAFooter_ThenRendersTheFooterRows()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert(
            "<table><thead><tr><th>H</th></tr></thead><tbody><tr><td>B</td></tr></tbody><tfoot><tr><td>F</td></tr></tfoot></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | H |
                | --- |
                | B |
                | F |
                """));
    }

    [Fact]
    public void Convert_WhenTheadRowHasNoHeaderCells_ThenItIsStillUsedAsTheHeader()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert(
            "<table><thead><tr><td align=\"center\">H</td></tr></thead><tbody><tr><th align=\"right\">R</th></tr></tbody></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | H |
                | :--: |
                | R |
                """));
    }

    [Fact]
    public void Convert_WhenTableHasNoTheadButARowOfHeaderCells_ThenUsesThatRowAsTheHeader()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("<table><tr><th>H</th></tr><tr><td>B</td></tr></table>");

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | H |
                | --- |
                | B |
                """));
    }

    [Fact]
    public void Convert_WhenTablesAreDeeplyNested_ThenConvertsWithinTimeLimit()
    {
        // arrange
        var converter = CreateTableConverter();
        var html = string.Concat(Enumerable.Repeat("<table><tr><td>", MaximumNestedTableLevels)) + "x";
        var stopwatch = Stopwatch.StartNew();

        // act
        var markdown = converter.Convert(html);
        stopwatch.Stop();

        // assert
        markdown.Should()
            .Contain("x");
        stopwatch.Elapsed.Should()
            .BeLessThan(TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData("<table></table>")]
    [InlineData("<table><tr></tr></table>")]
    public void Render_WhenTableHasNoCellsAndNoCaption_ThenReturnsAnEmptyString(string html)
    {
        // arrange
        MarkdownTableTagRenderer sut = new();
        var table = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html)
            .QuerySelector("table")!;
        HtmlTagRenderingContext context = new(
            new MarkdownRenderer([], true, ConverterOptions.DefaultMaxDepth, ConverterOptions.DefaultMaxAddedTableCells),
            ConversionContext.Default);

        // act
        var markdown = sut.Render(table, context);

        // assert
        markdown.Should()
            .BeEmpty();
    }

    [Fact]
    public void Convert_WhenRowSpansLeaveGapsInTheNextRow_ThenFillsTheGapsFromTheLeft()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert("""
                                         <table>
                                             <tr><th>A</th><th rowspan="2">B</th><th>C</th><th rowspan="2">D</th></tr>
                                             <tr><td>First</td><td>Second</td><td>Third</td></tr>
                                         </table>
                                         """);

        // assert
        markdown.Should()
            .Be(NormaliseLineEndings("""
                | A | B | C | D |  |
                | --- | --- | --- | --- | --- |
                | First |  | Second |  | Third |
                """));
    }

    [Theory]
    [InlineData("colspan")]
    [InlineData("rowspan")]
    public void Convert_WhenASpanAddsExactlyTheMaximumNumberOfCells_ThenConvertsTheTable(string attributeName)
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert($"<table><tr><td {attributeName}={MaximumAddedCells + 1}>x</td></tr></table>");

        // assert
        markdown.Should()
            .StartWith("|")
            .And.Contain("| x |");
    }

    [Theory]
    [InlineData("colspan=\"10002\"")]
    [InlineData("rowspan=\"10002\"")]
    [InlineData("colspan=\"200\" rowspan=\"200\"")]
    [InlineData("colspan=\"1000\" rowspan=\"65534\"")]
    [InlineData("colspan=\"2147483647\"")]
    [InlineData("rowspan=\"2147483647\"")]
    [InlineData("colspan=\"2147483647\" rowspan=\"2147483647\"")]
    public void Convert_WhenSpansAddTooManyCells_ThenPreservesTheTableAsRawHtml(string spans)
    {
        // arrange
        var converter = CreateTableConverter();
        var html = $"<table><tbody><tr><td {spans}>x</td></tr></tbody></table>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(html);
    }

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(73, 137, false)]
    public void Convert_WhenUnevenRowsNeedPadding_ThenConvertsOnlyWithinTheMaximumNumberOfAddedCells(
        int cellCount, int emptyRowCount, bool isConverted)
    {
        // arrange
        var converter = CreateTableConverter();
        var html = $"<table><tbody><tr>{Repeat("<td>x</td>", cellCount)}</tr>{Repeat("<tr></tr>", emptyRowCount)}</tbody></table>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.StartsWith('|')
            .Should()
            .Be(isConverted);
        (markdown == html).Should()
            .Be(!isConverted);
    }

    [Fact]
    public void Convert_WhenARowSpanAfterManyCellsLeavesTooManyGaps_ThenPreservesTheTableAsRawHtml()
    {
        // arrange
        var converter = CreateTableConverter();
        var html = $"<table><tbody><tr>{Repeat("<td>x</td>", 2000)}<td rowspan=\"6\">y</td></tr></tbody></table>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(html);
    }

    [Fact]
    public void Convert_WhenOverlappingSpansCoverTooManyCells_ThenPreservesTheTableAsRawHtml()
    {
        // arrange
        var converter = CreateTableConverter();
        // Each row starts its large span one column further left, so the spans overlap within a grid of 59 by 100.
        var rows = string.Concat(Enumerable.Range(0, 20)
            .Select(index => $"<tr><td colspan=\"{50 - index}\">x</td><td colspan=\"50\" rowspan=\"40\">y</td></tr>"));
        var html = $"<table><tbody>{rows}</tbody></table>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(html);
    }

    [Fact]
    public void Convert_WhenTablesTogetherAddTooManyCells_ThenPreservesOnlyTheTablesThatDoNotFit()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert(
            CreateSpannedTable("first", 6001) + CreateSpannedTable("second", 4002) + CreateSpannedTable("third", 4001)
            + CreateSpannedTable("fourth", 2));

        // assert
        markdown.Should()
            .Contain("| first |")
            .And.Contain(CreateSpannedTable("second", 4002))
            .And.Contain("| third |")
            .And.Contain(CreateSpannedTable("fourth", 2));
    }

    [Fact]
    public void Convert_WhenTheConverterIsReused_ThenEachConversionMayAddTheMaximumNumberOfCells()
    {
        // arrange
        var converter = CreateTableConverter();
        var html = CreateSpannedTable("x", MaximumAddedCells + 1);
        var first = converter.Convert(html);

        // act
        var second = converter.Convert(html);

        // assert
        second.Should()
            .StartWith("|")
            .And.Be(first);
    }

    [Theory]
    [InlineData(1, 10_002)]
    [InlineData(150, 100)]
    public void Convert_WhenALargeTableNeedsNoAddedCells_ThenConvertsTheTable(int rowCount, int columnCount)
    {
        // arrange
        var converter = CreateTableConverter();
        var row = $"<tr>{Repeat("<td>x</td>", columnCount)}</tr>";

        // act
        var markdown = converter.Convert($"<table>{Repeat(row, rowCount)}</table>");

        // assert
        markdown.Should()
            .StartWith("|");
        markdown.Count(character => character == 'x')
            .Should()
            .Be(rowCount * columnCount);
    }

    [Fact]
    public void Convert_WhenABlockquoteRendersATableRepeatedly_ThenCountsItsAddedCellsOnce()
    {
        // arrange
        var converter = CreateTableConverter();

        // act
        var markdown = converter.Convert($"<blockquote><p>{CreateSpannedTable("x", 6001)}</p></blockquote>");

        // assert
        markdown.Should()
            .Contain("| x |")
            .And.NotContain("<table>");
    }

    // Each table fits within the limit on its own, so only their combined size can exceed it.
    [Fact]
    public void RenderChildren_WhenNestedTablesTogetherExceedTheNestedTextLimit_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        const string html =
            "<table><tbody><tr><td><table><tbody><tr><td>x</td></tr></tbody></table></td></tr></tbody></table>";
        var body = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html)
            .Body!;
        MarkdownRenderer sut = new([], true, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells, html.Length);

        // act
        var action = () => sut.RenderChildren(body, ConversionContext.Default);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Fact]
    public void Convert_WhenARowHasManyCells_ThenConvertsWithinTimeLimit()
    {
        // arrange
        var converter = CreateTableConverter();
        var html = $"<table><tr>{Repeat("<td>x", 100_000)}</table>";
        var stopwatch = Stopwatch.StartNew();

        // act
        var markdown = converter.Convert(html);
        stopwatch.Stop();

        // assert
        markdown.Should()
            .StartWith("|");
        stopwatch.Elapsed.Should()
            .BeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void MaxAddedTableCells_WhenNotSet_ThenDefaultsToTenThousand()
    {
        // arrange
        ConverterOptions options = new();

        // act
        var maxAddedTableCells = options.MaxAddedTableCells;

        // assert
        maxAddedTableCells.Should()
            .Be(10_000);
        ConverterOptions.DefaultMaxAddedTableCells.Should()
            .Be(10_000);
        ConverterOptions.MaxAddedTableCellsLimit.Should()
            .Be(100_000);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(100_001)]
    [InlineData(int.MaxValue)]
    public void Constructor_WhenMaxAddedTableCellsIsOutOfRange_ThenThrowsArgumentOutOfRangeException(
        int maxAddedTableCells)
    {
        // arrange
        Action<ConverterOptions> options = converterOptions =>
            converterOptions.MaxAddedTableCells = maxAddedTableCells;

        // act
        Action action = () => _ = new Converter(options);

        // assert
        var exception = action.Should()
            .Throw<ArgumentOutOfRangeException>()
            .WithParameterName("options")
            .WithMessage("MaxAddedTableCells must be between 0 and 100000.*")
            .Which;
        exception.ActualValue.Should()
            .Be(maxAddedTableCells);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(100_000)]
    public void Convert_WhenMaxAddedTableCellsIsSet_ThenConvertsOnlyTablesWithinTheLimit(int maxAddedTableCells)
    {
        // arrange
        var converter = CreateTableConverter(maxAddedTableCells);
        var tableAtTheLimit = CreateSpannedTable("x", maxAddedTableCells + 1);
        var tableOverTheLimit = CreateSpannedTable("x", maxAddedTableCells + 2);

        // act
        var converted = converter.Convert(tableAtTheLimit);
        var preserved = converter.Convert(tableOverTheLimit);

        // assert
        converted.Should()
            .StartWith("|")
            .And.Contain("| x |");
        preserved.Should()
            .Be(tableOverTheLimit);
    }

    [Fact]
    public void Convert_WhenMaxAddedTableCellsIsSetWithATableRendererAdded_ThenAppliesTheLimit()
    {
        // arrange
        Converter converter = new(options =>
        {
            options.TagRenderers.Add(new MarkdownTableTagRenderer());
            options.MaxAddedTableCells = 5;
        });
        var html = CreateSpannedTable("x", 7);

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(html);
    }

    [Fact]
    public void Convert_WhenMaxAddedTableCellsIsSet_ThenTablesInOneConversionShareTheLimit()
    {
        // arrange
        var converter = CreateTableConverter(5);
        var html = CreateSpannedTable("first", 5) + CreateSpannedTable("second", 3) + CreateSpannedTable("third", 2);
        var first = converter.Convert(html);

        // act
        var second = converter.Convert(html);

        // assert
        second.Should()
            .Contain("| first |")
            .And.Contain(CreateSpannedTable("second", 3))
            .And.Contain("| third |")
            .And.Be(first);
    }

    // The number of cells that one conversion may add by default for spans and padding.
    private const int MaximumAddedCells = 10_000;

    // Close to the deepest nesting of this shape that the default options accept, as the parser caps its depth at 512.
    private const int MaximumNestedTableLevels = 120;

    private static Converter CreateTableConverter() =>
        new(options => options.TagRenderers.Add(new MarkdownTableTagRenderer()));

    private static Converter CreateTableConverter(int maxAddedTableCells) =>
        new(options =>
        {
            options.ConvertTables = true;
            options.MaxAddedTableCells = maxAddedTableCells;
        });

    private static string CreateSpannedTable(string content, int columnSpan) =>
        $"<table><tbody><tr><td colspan=\"{columnSpan}\">{content}</td></tr></tbody></table>";

    private static string Repeat(string value, int count) =>
        string.Concat(Enumerable.Repeat(value, count));

    private static string NormaliseLineEndings(string value) =>
        value.ReplaceLineEndings(Environment.NewLine);
}
