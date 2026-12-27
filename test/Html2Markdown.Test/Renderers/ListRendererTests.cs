using System;
using System.Diagnostics;
using System.Linq;
using AngleSharp.Dom;

namespace Html2Markdown.Test.Renderers;

public class ListRendererTests
{
    [Theory]
    [InlineData("<ul><li><ul></ul></li></ul>")]
    [InlineData("<ul><li><ul></ul><ul></ul></li></ul>")]
    public void Convert_WhenAListItemOnlyContainsEmptyNestedLists_ThenRemovesTheList(string html)
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .BeEmpty();
    }

    [Fact]
    public void Convert_WhenAnEmptyListItemContainsANestedListWithAnEmptyItem_ThenIgnoresTheEmptyItem()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ul><li><ul><li></li><li>Item</li></ul></li></ul>");

        // assert
        markdown.Should()
            .Be("*   1.  Item");
    }

    [Fact]
    public void Convert_WhenAnEmptyListItemContainsANestedListWithSeveralItems_ThenNumbersEachItemOnItsOwnLine()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ul><li><ul><li>One</li><li>Two</li><li>Three</li></ul></li></ul>");

        // assert
        markdown.Should()
            .Be($"*   1.  One{Environment.NewLine}    2.  Two{Environment.NewLine}    3.  Three");
    }

    [Fact]
    public void Convert_WhenAnEmptyListContainsANestedListDirectly_ThenRendersTheNestedList()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ul><ul><li>Nested</li></ul></ul>");

        // assert
        markdown.Should()
            .Be("*   Nested");
    }

    [Fact]
    public void Convert_WhenOrderedListContainsOnlyNestedOrderedList_ThenRendersWithCompatibilityMixedListFormatting()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ol><li><ol><li>One</li><li>Two</li></ol></li></ol>");

        // assert
        markdown.Should()
            .Be($"*   1.  One{Environment.NewLine}    2.  Two");
    }

    [Fact]
    public void Convert_WhenEmptyNestedListItemContainsAnotherNestedListAtDepthTwo_ThenIndentsCorrectly()
    {
        // arrange
        Converter converter = new();

        // act
        var html = "<ul><li>Level 1<ul><li><ul><li>Level 3</li></ul></li></ul></li></ul>";
        var markdown = converter.Convert(html);

        // assert
        // We want to make sure the indentation is correct and it is not formatted using top-level formatting
        markdown.Should()
            .Be($"*   Level 1{Environment.NewLine}{Environment.NewLine}        *   Level 3");
    }

    [Theory]
    [InlineData("ul", "*   ")]
    [InlineData("ol", "1.  ")]
    public void Convert_WhenListsAreNested_ThenIndentsEachLevel(string tag, string prefix)
    {
        // arrange
        Converter converter = new();
        var html = $"<{tag}><li>One<{tag}><li>Two<{tag}><li>Three</li></{tag}></li></{tag}></li></{tag}>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be($"{prefix}One{Environment.NewLine}{Environment.NewLine}    {prefix}Two" +
                $"{Environment.NewLine}{Environment.NewLine}        {prefix}Three");
    }

    [Fact]
    public void Convert_WhenListContainsAnItemWithOnlyEmptyNestedListInTheMiddle_ThenDoesNotInsertBlankLine()
    {
        // arrange
        Converter converter = new();

        // act
        var html = "<ul><li>One</li><li><ul></ul></li><li>Two</li></ul>";
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be($"*   One{Environment.NewLine}*   Two");
    }

    [Fact]
    public void Convert_WhenOrderedListItemHasAnEmptyParagraphAndANestedList_ThenRendersWithCompatibilityMixedListFormatting()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ol><li><p></p><ol><li>One</li></ol></li><li>Two</li></ol>");

        // assert
        markdown.Should()
            .Be($"*   1.  One{Environment.NewLine}*   Two");
    }

    [Fact]
    public void Convert_WhenOrderedListWithinAListHasAnItemContainingOnlyANestedList_ThenKeepsOrderedListFormatting()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ul><li>A<ol><li><ol><li>B</li></ol></li><li>C</li></ol></li></ul>");

        // assert
        markdown.Should()
            .Contain("2.  C");
    }

    [Fact]
    public void Convert_WhenAListItemIsWithinATableInALaterOrderedListItem_ThenItUsesThatItemsNumber()
    {
        // arrange
        Converter converter = new(options => options.ConvertTables = true);

        // act
        var markdown = converter.Convert("<ol><li>A</li><li><table><tr><td><li>X</li></td></tr></table></li></ol>");

        // assert
        markdown.Should()
            .Contain("| 2. X |");
    }

    [Fact]
    public void Convert_WhenOrderedListItemHasAnImageAndANestedList_ThenKeepsOrderedListFormatting()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ol><li><img src=\"a.png\"><ol><li>One</li></ol></li></ol>");

        // assert
        markdown.Should()
            .StartWith("1.  ![](a.png)");
    }

    [Fact]
    public void Convert_WhenCompatibilityMixedListItemHasAValue_ThenIgnoresTheValue()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<ol><li><ol><li>One</li></ol></li><li value=\"5\">Two</li></ol>");

        // assert
        markdown.Should()
            .Be($"*   1.  One{Environment.NewLine}*   Two");
    }

    [Fact]
    public void Convert_WhenOrderedListsAreNestedInsideInlineElements_ThenEachElementIsRenderedOnce()
    {
        // arrange
        const int levels = 50;
        CountingTagRenderer renderer = new();
        Converter converter = new(options => options.TagRenderers.Add(renderer));

        // act
        converter.Convert(NestOrderedListsInsideInlineElements(levels));

        // assert
        renderer.Count.Should()
            .Be(levels);
    }

    [Fact]
    public void Convert_WhenOrderedListsAreDeeplyNestedInsideInlineElements_ThenConvertsWithinTimeLimit()
    {
        // arrange
        Converter converter = new();
        var html = NestOrderedListsInsideInlineElements(MaximumInlineNestedListLevels);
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
    [InlineData("<li>x", "*   x")]
    [InlineData("<blockquote><li>x</li></blockquote>", "> *   x")]
    [InlineData("<table><tr><th><li>x</li></th></tr></table>", "| * x |\n| --- |")]
    [InlineData("<li>x</li><li>y</li>", "*   x\n*   y")]
    [InlineData("<li>x<ul><li>y</li></ul></li>", "*   x\n\n*   y")]
    public void Convert_WhenAListItemIsOutsideAList_ThenRendersItWithoutIndentation(string html, string expected)
    {
        // arrange
        Converter converter = new(options => options.ConvertTables = true);

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.ReplaceLineEndings("\n")
            .Should()
            .Be(expected);
    }

    // Blank lines are only collapsed at the end of a conversion, so a blockquote shows exactly what the list rendered.
    [Theory]
    [InlineData("<ul><li>a<ul><ul><li></li></ul><ul><li>b</li></ul></ul></li></ul>",
        "> *   a\n> \n> \n> \n>     *   b")]
    [InlineData("<ul><li>a<ul><li></li></ul><ul><li>b</li></ul></li><li>c</li></ul>",
        "> *   a\n> \n>     *   b\n> *   c")]
    [InlineData("<ul><li>a<ul><li>b</li></ul><ul><li></li></ul></li><li>c</li></ul>",
        "> *   a\n> \n>     *   b\n> *   c")]
    [InlineData("<ul><li>a<ul><ul><ul><li>b</li></ul></ul><ul><li>c</li></ul></ul></li></ul>",
        "> *   a\n> \n>     *   b\n> \n>     *   c")]
    [InlineData("a<ul></ul>b", "> ab")]
    [InlineData("a<ul><li></li></ul>b", "> a\n> \n> \n> \n> b")]
    [InlineData("a<ul><li>x</li></ul>b", "> a\n> \n> *   x\n> \n> b")]
    public void Convert_WhenABlockquoteContainsListsWithEmptyItems_ThenKeepsTheBlankLinesAroundThem(string html,
        string expected)
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert($"<blockquote>{html}</blockquote>");

        // assert
        markdown.ReplaceLineEndings("\n")
            .Should()
            .Be(expected);
    }

    // Close to the deepest nesting of this shape that the default options accept, as the parser caps its depth at 512.
    private const int MaximumInlineNestedListLevels = 160;

    private static string NestOrderedListsInsideInlineElements(int levels) =>
        string.Concat(Enumerable.Repeat("<ol><li><b>", levels)) + "x";

    private sealed class CountingTagRenderer : IHtmlTagRenderer
    {
        public int Count { get; private set; }

        public string TagName => "b";

        public string Render(IElement element, HtmlTagRenderingContext context)
        {
            Count++;

            return context.RenderChildren(element);
        }
    }
}
