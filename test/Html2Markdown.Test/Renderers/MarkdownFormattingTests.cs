using System;
using Html2Markdown.Renderers;

namespace Html2Markdown.Test.Renderers;

public class MarkdownFormattingTests
{
    [Theory]
    [InlineData("<pre>plain</pre>", "plain")]
    [InlineData("<pre>a<b>b<i>c</i></b>d</pre>", "abcd")]
    [InlineData("<pre>a<!-- comment -->b</pre>", "ab")]
    [InlineData("<pre></pre>", "")]
    public void TextContent_WhenCalled_ThenMatchesTheDomTextContent(string html, string expected)
    {
        // arrange
        var element = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html)
            .QuerySelector("pre")!;

        // act
        var result = MarkdownFormatting.TextContent(element);

        // assert
        result.Should()
            .Be(expected)
            .And.Be(element.TextContent);
    }

    [Fact]
    public void TextContent_WhenTheElementIsDeeplyNested_ThenReturnsTheTextWithoutOverflowingTheStack()
    {
        // arrange
        var html = "<pre>" + string.Concat(System.Linq.Enumerable.Repeat("<span>", 100_000)) + "x";
        var element = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html)
            .QuerySelector("pre")!;

        // act
        var result = MarkdownFormatting.TextContent(element);

        // assert
        result.Should()
            .Be("x");
    }

    [Fact]
    public void Wrap_WhenTheContentIsEmpty_ThenReturnsAnEmptyString()
    {
        // arrange
        var content = string.Empty;

        // act
        var result = MarkdownFormatting.Wrap(content, "**");

        // assert
        result.Should()
            .BeEmpty();
    }

    [Fact]
    public void Wrap_WhenTheContentHasNoSurroundingWhitespace_ThenWrapsTheContentWithTheMarker()
    {
        // arrange
        const string content = "bold";

        // act
        var result = MarkdownFormatting.Wrap(content, "**");

        // assert
        result.Should()
            .Be("**bold**");
    }

    [Fact]
    public void Wrap_WhenTheContentHasLeadingWhitespace_ThenMovesASingleSpaceOutsideTheMarker()
    {
        // arrange
        const string content = "  bold";

        // act
        var result = MarkdownFormatting.Wrap(content, "*");

        // assert
        result.Should()
            .Be(" *bold*");
    }

    [Fact]
    public void Wrap_WhenTheContentHasTrailingWhitespace_ThenMovesASingleSpaceOutsideTheMarker()
    {
        // arrange
        const string content = "bold  ";

        // act
        var result = MarkdownFormatting.Wrap(content, "*");

        // assert
        result.Should()
            .Be("*bold* ");
    }

    [Fact]
    public void Wrap_WhenTheContentHasWhitespaceAtBothEnds_ThenMovesASingleSpaceToEachSideOfTheMarker()
    {
        // arrange
        const string content = "\tbold\n";

        // act
        var result = MarkdownFormatting.Wrap(content, "**");

        // assert
        result.Should()
            .Be(" **bold** ");
    }

    [Fact]
    public void Wrap_WhenTheContentHasInnerWhitespace_ThenPreservesTheInnerWhitespace()
    {
        // arrange
        const string content = "  bold  text  ";

        // act
        var result = MarkdownFormatting.Wrap(content, "**");

        // assert
        result.Should()
            .Be(" **bold  text** ");
    }

    [Fact]
    public void Block_WhenGivenContent_ThenSurroundsItWithTwoBlankLines()
    {
        // arrange
        const string content = "content";

        // act
        var result = MarkdownFormatting.Block(content);

        // assert
        result.Should()
            .Be(
                $"{Environment.NewLine}{Environment.NewLine}content{Environment.NewLine}{Environment.NewLine}");
    }

    [Theory]
    [InlineData("one  two", "one two")]
    [InlineData("  one \t two \n three  ", "one two three")]
    [InlineData("single", "single")]
    [InlineData("   ", "")]
    [InlineData("", "")]
    public void CollapseWhitespace_WhenGivenAValue_ThenReducesRunsOfWhitespaceToASingleSpace(string value,
        string expected)
    {
        // arrange
        // act
        var result = MarkdownFormatting.CollapseWhitespace(value);

        // assert
        result.Should()
            .Be(expected);
    }

    [Fact]
    public void CollapseWhitespace_WhenTheValueIsAlreadyNormalised_ThenReturnsTheOriginalInstance()
    {
        // arrange
        const string value = "one two three";

        // act
        var result = MarkdownFormatting.CollapseWhitespace(value);

        // assert
        result.Should()
            .BeSameAs(value);
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereAreCarriageReturns_ThenRemovesThem()
    {
        // arrange
        const string markdown = "one\r\ntwo\rthree";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be($"one{Environment.NewLine}twothree");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereIsASingleNewLine_ThenReplacesItWithTheEnvironmentNewLine()
    {
        // arrange
        const string markdown = "one\ntwo";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be($"one{Environment.NewLine}two");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereAreTwoNewLines_ThenKeepsBothOfThem()
    {
        // arrange
        const string markdown = "one\n\ntwo";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be($"one{Environment.NewLine}{Environment.NewLine}two");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereAreMoreThanTwoNewLines_ThenLimitsThemToTwo()
    {
        // arrange
        const string markdown = "one\n\n\n\ntwo";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be($"one{Environment.NewLine}{Environment.NewLine}two");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenNewLinesAreSeparatedByContent_ThenCountsEachRunSeparately()
    {
        // arrange
        const string markdown = "one\n\n\ntwo\n\n\nthree";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be(
                $"one{Environment.NewLine}{Environment.NewLine}two{Environment.NewLine}{Environment.NewLine}three");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereIsNoWhitespaceToNormalise_ThenReturnsTheMarkdownUnchanged()
    {
        // arrange
        const string markdown = "one two three";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .BeSameAs(markdown);
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenNewLineIsAtIndexOne_ThenReplacesItWithEnvironmentNewLine()
    {
        // arrange
        const string markdown = "o\nt";

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be($"o{Environment.NewLine}t");
    }

    [Fact]
    public void NormaliseBlockWhitespace_WhenThereIsALargeBlockOfMultilineContent_ThenPreservesTheExpectedOutput()
    {
        // arrange
        var markdown = string.Concat(
            "one\r\n",
            new string('a', 256),
            "\n\n\n",
            new string('b', 256),
            "\r\n",
            "three");

        var expected = string.Concat(
            "one",
            Environment.NewLine,
            new string('a', 256),
            Environment.NewLine,
            Environment.NewLine,
            new string('b', 256),
            Environment.NewLine,
            "three");

        // act
        var result = MarkdownFormatting.NormaliseBlockWhitespace(markdown);

        // assert
        result.Should()
            .Be(expected);
    }
}