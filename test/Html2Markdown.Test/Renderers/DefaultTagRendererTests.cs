using System;
using System.Collections.Generic;
using System.Linq;
using Html2Markdown.Renderers;

namespace Html2Markdown.Test.Renderers;

public class DefaultTagRendererTests
{
    [Fact]
    public void TagName_WhenTheDefaultRenderersAreCreated_ThenTheyExposeTheirHtmlTagName()
    {
        // arrange
        List<IHtmlTagRenderer> renderers =
        [
            new AnchorTagRenderer(),
            new BoldTagRenderer(),
            new BlockquoteTagRenderer(),
            new BreakTagRenderer(),
            new CanvasTagRenderer(),
            new CodeTagRenderer(),
            new DivTagRenderer(),
            new EmphasisTagRenderer(),
            new Heading1TagRenderer(),
            new Heading2TagRenderer(),
            new Heading3TagRenderer(),
            new Heading4TagRenderer(),
            new Heading5TagRenderer(),
            new Heading6TagRenderer(),
            new HeadTagRenderer(),
            new HorizontalRuleTagRenderer(),
            new IncludedFrameTagRenderer(),
            new ImageTagRenderer(),
            new ItalicTagRenderer(),
            new ListItemTagRenderer(),
            new LinkTagRenderer(),
            new MetaTagRenderer(),
            new OrderedListTagRenderer(),
            new ParagraphTagRenderer(),
            new PreformattedTagRenderer(),
            new ScriptTagRenderer(),
            new StrongTagRenderer(),
            new StyleTagRenderer(),
            new TableTagRenderer(),
            new TitleTagRenderer(),
            new UnorderedListTagRenderer()
        ];

        // act
        var tagNames = renderers.Select(renderer => renderer.TagName)
            .ToList();

        // assert
        tagNames.Should()
            .Equal("a", "b", "blockquote", "br", "canvas", "code", "div", "em", "h1", "h2", "h3", "h4", "h5", "h6",
                "head", "hr", "iframe", "img", "i", "li", "link", "meta", "ol", "p", "pre", "script", "strong",
                "style", "table", "title", "ul");
    }

    [Fact]
    public void Defaults_WhenTheDefaultRenderersAreRequested_ThenEveryTagIsRegisteredOnlyOnce()
    {
        // arrange
        var renderers = HtmlTagRenderers.Defaults;

        // act
        var tagNames = renderers.Select(renderer => renderer.TagName)
            .ToList();

        // assert
        tagNames.Should()
            .OnlyHaveUniqueItems();
    }

    [Fact]
    public void Convert_WhenTheBoldRendererIsRegisteredExplicitly_ThenWrapsTheContentInDoubleAsterisks()
    {
        // arrange
        Converter converter = new(options => options.TagRenderers.Add(new BoldTagRenderer()));

        // act
        var markdown = converter.Convert("<b>bold</b>");

        // assert
        markdown.Should()
            .Be("**bold**");
    }

    [Fact]
    public void Convert_WhenTheStrongRendererIsRegisteredExplicitly_ThenWrapsTheContentInDoubleAsterisks()
    {
        // arrange
        Converter converter = new(options => options.TagRenderers.Add(new StrongTagRenderer()));

        // act
        var markdown = converter.Convert("<strong>strong</strong>");

        // assert
        markdown.Should()
            .Be("**strong**");
    }

    [Fact]
    public void Convert_WhenTheEmphasisRendererIsRegisteredExplicitly_ThenWrapsTheContentInASingleAsterisk()
    {
        // arrange
        Converter converter = new(options => options.TagRenderers.Add(new EmphasisTagRenderer()));

        // act
        var markdown = converter.Convert("<em>emphasis</em>");

        // assert
        markdown.Should()
            .Be("*emphasis*");
    }

    [Fact]
    public void Convert_WhenTheItalicRendererIsRegisteredExplicitly_ThenWrapsTheContentInASingleAsterisk()
    {
        // arrange
        Converter converter = new(options => options.TagRenderers.Add(new ItalicTagRenderer()));

        // act
        var markdown = converter.Convert("<i>italic</i>");

        // assert
        markdown.Should()
            .Be("*italic*");
    }

    [Theory]
    [InlineData("<script>alert('x');</script>Text")]
    [InlineData("<style>body { color: red; }</style>Text")]
    public void Convert_WhenThereIsAnIgnoredTag_ThenRendersNothingForIt(string html)
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be("Text");
    }

    [Theory]
    [InlineData("<img>", "![]()")]
    [InlineData("""<img src="/image.png">""", "![](/image.png)")]
    [InlineData("""<img alt="Alt text">""", "![Alt text]()")]
    public void Convert_WhenAnImageIsMissingAttributes_ThenTreatsThemAsEmpty(string html, string expected)
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(expected);
    }

    [Fact]
    public void Convert_WhenAWrappedTagHasNoContent_ThenRendersNothingForIt()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<p>Hello <strong></strong>World</p>");

        // assert
        markdown.Should()
            .Be("Hello World");
    }

    [Fact]
    public void Convert_WhenThereIsAnHtmlComment_ThenRendersNothingForIt()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<p>Hello<!-- a comment --> World</p>");

        // assert
        markdown.Should()
            .Be("Hello World");
    }

    [Fact]
    public void Convert_WhenAMultilineBlockquoteContainsAnHtmlComment_ThenRendersNothingForTheComment()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<blockquote><p>Line 1<br />Line 2<br />Line 3<!-- a comment --></p></blockquote>");

        // assert
        markdown.Should()
            .Be($"> Line 1  {Environment.NewLine}> Line 2  {Environment.NewLine}> Line 3");
    }

    [Fact]
    public void Convert_WhenBlockquoteParagraphHasMultipleLineBreaksAndStyles_ThenRendersCorrectly()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<blockquote><p>Line 1 <em>italic</em><br />Line 2 <strong>bold</strong><br />Line 3</p></blockquote>");

        // assert
        markdown.Should()
            .Be($"> Line 1 _italic_  {Environment.NewLine}> Line 2 **bold**  {Environment.NewLine}> Line 3");
    }

    [Fact]
    public void Convert_WhenBlockquoteParagraphHasSingleLineBreak_ThenRendersWithSwappedParts()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<blockquote><p>Line 1<br />Line 2</p></blockquote>");

        // assert
        markdown.Should()
            .Be($"> Line 2{Environment.NewLine}> {Environment.NewLine}{Environment.NewLine}> Line 1");
    }

    [Fact]
    public void Convert_WhenMultilineBlockquoteHasLinesWithoutParagraphTag_ThenTrimsLinesCorrectly()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<blockquote>Line 1\r\nLine 2\nLine 3</blockquote>");

        // assert
        markdown.Should()
            .Be($"> Line 1{Environment.NewLine}> Line 2{Environment.NewLine}> Line 3");
    }

    [Fact]
    public void Convert_WhenNestedBlockquoteParagraphHasNoLineBreaks_ThenQuotesEachLevel()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(NestInBlockquoteParagraphs("x"));

        // assert
        markdown.Should()
            .Be("> a > a > x");
    }

    [Fact]
    public void Convert_WhenNestedBlockquoteParagraphHasSingleLineBreak_ThenRendersWithSwappedParts()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(NestInBlockquoteParagraphs("x<br>y"));

        // assert
        markdown.Should()
            .Be("> a > a > y > > x");
    }

    [Fact]
    public void Convert_WhenNestedBlockquoteParagraphHasMultipleLineBreaks_ThenQuotesEachLineAtEachLevel()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(NestInBlockquoteParagraphs("x<br>y<br>z"));

        // assert
        markdown.Should()
            .Be(string.Join(Environment.NewLine,
                "> a", "> ", "> > a", "> > ", "> > > x  ", "> > > y  ", "> > > z"));
    }

    [Fact]
    public void Convert_WhenNestedBlockquotesAreInAList_ThenDoesNotReuseTheResultRenderedOutsideTheListContext()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert(
            "<ul><li><blockquote><p>q<object><blockquote>a<p>b</p>c</blockquote></object></p></blockquote></li></ul>");

        // assert
        markdown.Should()
            .Be("*   > q > abc");
    }

    [Fact]
    public void Convert_WhenIdenticalBlockquotesAreSiblings_ThenRendersEach()
    {
        // arrange
        Converter converter = new();

        // act
        var markdown = converter.Convert("<blockquote><p>a</p></blockquote><blockquote><p>a</p></blockquote>");

        // assert
        markdown.Should()
            .Be($"> a{Environment.NewLine}{Environment.NewLine}> a");
    }

    // An object element keeps the paragraph open, so the next blockquote is nested inside it.
    private static string NestInBlockquoteParagraphs(string content) =>
        $"<blockquote><p>a<object><blockquote><p>a<object><blockquote><p>{content}";
}
