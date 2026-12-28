using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using AngleSharp.Html.Parser.Tokens;
using AngleSharp.Text;

namespace Html2Markdown.Test;

public class NestingDepthTests
{
    private const int AttackDepth = 100_000;

    [Fact]
    public void MaxDepth_WhenNotSet_ThenDefaultsToOneThousand()
    {
        // arrange
        ConverterOptions options = new();

        // act
        var maxDepth = options.MaxDepth;

        // assert
        maxDepth.Should()
            .Be(1000);
        ConverterOptions.DefaultMaxDepth.Should()
            .Be(1000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WhenMaxDepthIsNotPositive_ThenThrowsArgumentOutOfRangeException(int maxDepth)
    {
        // arrange
        Action<ConverterOptions> options = converterOptions => converterOptions.MaxDepth = maxDepth;

        // act
        var action = () => _ = new Converter(options);

        // assert
        action.Should()
            .Throw<ArgumentOutOfRangeException>()
            .WithParameterName("options")
            .WithMessage("MaxDepth must be greater than zero.*")
            .Which.ActualValue.Should()
            .Be(maxDepth);
    }

    [Fact]
    public void Convert_WhenNestingEqualsMaxDepth_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        var markdown = converter.Convert(Nest("span", 10, "x"));

        // assert
        markdown.Should()
            .Be("x");
    }

    [Fact]
    public void Convert_WhenNestingExceedsMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        var action = () => converter.Convert(Nest("span", 11, "x"));

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(10);
    }

    [Fact]
    public void Convert_WhenNestingIsAttackSizedWithDefaultOptions_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new();

        // act
        var action = () => converter.Convert(Nest("span", AttackDepth, "x"));

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
    }

    [Theory]
    [InlineData("blockquote")]
    [InlineData("strong")]
    [InlineData("em")]
    public void Convert_WhenKnownTagsAreDeeplyNested_ThenThrowsHtmlNestingTooDeepException(string tagName)
    {
        // arrange
        Converter converter = new();

        // act
        var action = () => converter.Convert(Nest(tagName, 20_000, "x"));

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Theory]
    [InlineData("em")]
    [InlineData("i")]
    [InlineData("strong")]
    [InlineData("b")]
    public void Convert_WhenInlineTagsAreDeeplyNestedInABlockquoteParagraph_ThenThrowsHtmlNestingTooDeepException(
        string tagName)
    {
        // arrange
        Converter converter = new();

        // act
        var action = () => converter.Convert($"<blockquote><p>{Nest(tagName, AttackDepth, "x")}");

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
    }

    // The hard line breaks make the blockquote renderer return the paragraph as it rendered it itself, so only the
    // depth counted by that renderer can reject the input.
    [Theory]
    [InlineData("em")]
    [InlineData("i")]
    [InlineData("strong")]
    [InlineData("b")]
    public void Convert_WhenInlineTagsInABlockquoteParagraphExceedMaxDepth_ThenThrowsHtmlNestingTooDeepException(
        string tagName)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        var action = () => converter.Convert($"<blockquote><p>a<br>b<br>{Nest(tagName, 10, "x")}");

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(10);
    }

    [Theory]
    [InlineData("em")]
    [InlineData("i")]
    [InlineData("strong")]
    [InlineData("b")]
    public void Convert_WhenInlineTagsInABlockquoteParagraphEqualMaxDepth_ThenConverts(string tagName)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        var markdown = converter.Convert($"<blockquote><p>a<br>b<br>{Nest(tagName, 9, "x")}");

        // assert
        markdown.Should()
            .StartWith("> a")
            .And.Contain("x");
    }

    [Fact]
    public void Convert_WhenManyInlineSiblingsAreInABlockquoteParagraph_ThenSiblingsDoNotCountTowardsTheDepth()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 3);
        var siblings = string.Concat(Enumerable.Repeat("<em>x</em><strong>y</strong>", 100));

        // act
        var markdown = converter.Convert($"<blockquote><p>a<br>b<br>{siblings}</p></blockquote>");

        // assert
        markdown.Should()
            .EndWith("_x_**y**");
    }

    [Fact]
    public void Convert_WhenInlineTagsInABlockquoteParagraphExhaustTheStackBeforeMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = int.MaxValue);
        var html = $"<blockquote><p>{Nest("em", AttackDepth, "x")}";

        // act
        var caught = ConvertOnSmallStack(converter, html);

        // assert
        caught.Should()
            .BeOfType<HtmlNestingTooDeepException>()
            .Which.InnerException.Should()
            .BeOfType<InsufficientExecutionStackException>();
    }

    // An object element keeps the paragraph open, so the next blockquote is nested inside it. Each level is three
    // elements deep, so 333 levels is the deepest nesting that the default options accept.
    [Theory]
    [InlineData(30)]
    [InlineData(333)]
    public void Convert_WhenBlockquotesAreDeeplyNestedInsideParagraphs_ThenConvertsWithinTimeLimit(int levels)
    {
        // arrange
        Converter converter = new();
        var html = NestBlockquotesInsideParagraphs(levels, "x");
        var stopwatch = Stopwatch.StartNew();

        // act
        var markdown = converter.Convert(html);
        stopwatch.Stop();

        // assert
        markdown.Should()
            .Be(string.Concat(Enumerable.Repeat("> ", levels)) + "x");
        stopwatch.Elapsed.Should()
            .BeLessThan(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Convert_WhenBlockquotesNestedInsideParagraphsExceedTheDefaultMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new();

        // act
        var action = () => converter.Convert(NestBlockquotesInsideParagraphs(334, "x"));

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Fact]
    public void Convert_WhenBlockquotesNestedInsideParagraphsEqualMaxDepth_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 9);

        // act
        var markdown = converter.Convert(NestBlockquotesInsideParagraphs(3, "x"));

        // assert
        markdown.Should()
            .Be("> > > x");
    }

    // The nested blockquotes are first rendered without counting their paragraphs, which fits within the maximum depth.
    // Reusing those results must not hide that the full nesting does not.
    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Convert_WhenBlockquotesNestedInsideParagraphsExceedMaxDepth_ThenThrowsHtmlNestingTooDeepException(
        int maxDepth)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = maxDepth);

        // act
        var action = () => converter.Convert(NestBlockquotesInsideParagraphs(3, "x"));

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(maxDepth);
    }

    [Theory]
    [InlineData(7, "> > [too deep]")]
    [InlineData(8, "> > x")]
    public void Convert_WhenCustomRendererCatchesNestingExceptionInNestedBlockquotes_ThenRendersForTheActualDepth(
        int maxDepth, string expected)
    {
        // arrange
        Converter converter = new(options =>
        {
            options.MaxDepth = maxDepth;
            options.TagRenderers.Add(new GuardedTagRenderer());
        });
        var html = $"<blockquote><p><object><blockquote><p><mark>{Nest("span", 2, "x")}";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(expected);
    }

    [Theory]
    [InlineData("<ul><li>")]
    [InlineData("<ol><li>")]
    [InlineData("<ul>")]
    [InlineData("<ol>")]
    public void Convert_WhenListsAreDeeplyNested_ThenThrowsHtmlNestingTooDeepException(string level)
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat(level, 20_000)) + "x";

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Fact]
    public void Convert_WhenNestedListElementsEqualMaxDepth_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 4);

        // act
        var markdown = converter.Convert("<ul><li>a<ul><li>b</li></ul></li></ul>");

        // assert
        markdown.Should()
            .Be($"*   a{Environment.NewLine}{Environment.NewLine}    *   b");
    }

    [Fact]
    public void Convert_WhenNestedListElementsExceedMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 3);

        // act
        var action = () => converter.Convert("<ul><li>a<ul><li>b</li></ul></li></ul>");

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Fact]
    public void Convert_WhenDirectlyNestedListsExceedMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 2);

        // act
        var action = () => converter.Convert("<ul><ul><ul><li>x</li></ul></ul></ul>");

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Theory]
    [InlineData("pre")]
    [InlineData("code")]
    public void Convert_WhenTextContentTagWrapsDeepNesting_ThenConvertsWithoutOverflowingTheStack(string tagName)
    {
        // arrange
        Converter converter = new();
        var html = $"<{tagName}>{Nest("span", AttackDepth, "x")}";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Contain("x");
    }

    [Fact]
    public void Convert_WhenManySiblingsAreAtShallowDepth_ThenSiblingsDoNotCountTowardsTheDepth()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 2);
        var html = string.Concat(Enumerable.Repeat("<span><span>x</span></span>", 2000));

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be(new string('x', 2000));
    }

    [Fact]
    public void Convert_WhenPreviousConversionWasTooDeep_ThenSubsequentConversionsSucceed()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        Action tooDeep = () => converter.Convert(Nest("span", 11, "x"));
        tooDeep.Should()
            .Throw<HtmlNestingTooDeepException>();

        // act
        var markdown = converter.Convert(Nest("span", 10, "y"));

        // assert
        markdown.Should()
            .Be("y");
    }

    [Fact]
    public void Convert_WhenCustomRendererCatchesNestingException_ThenDepthIsRestoredForSiblings()
    {
        // arrange
        Converter converter = new(options =>
        {
            options.MaxDepth = 3;
            options.TagRenderers.Add(new GuardedTagRenderer());
        });
        var html = $"<mark>{Nest("span", 3, "x")}</mark>{Nest("span", 3, "y")}";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .Be("[too deep]y");
    }

    [Fact]
    public void Convert_WhenStackIsExhaustedBeforeMaxDepth_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = int.MaxValue);
        var html = Nest("span", AttackDepth, "x");
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                converter.Convert(html);
            }
            catch (Exception exception)
            {
                caught = exception;
            }
        }, 1024 * 1024);

        // act
        thread.Start();
        thread.Join();

        // assert
        caught.Should()
            .BeOfType<HtmlNestingTooDeepException>()
            .Which.InnerException.Should()
            .BeOfType<InsufficientExecutionStackException>();
    }

    [Theory]
    [InlineData("<pre>", 3000)]
    [InlineData("<listing>", 3000)]
    [InlineData("<PRE>", 3000)]
    [InlineData("<pre><listing>", 1500)]
    [InlineData("<pre>", AttackDepth)]
    public void Convert_WhenAdjacentPreformattedTagsExceedDefaultMaxDepth_ThenThrowsHtmlNestingTooDeepException(
        string level, int repetitions)
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat(level, repetitions)) + "x";

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
    }

    [Fact]
    public void Convert_WhenAdjacentPreTagsEqualMaxDepth_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        var markdown = converter.Convert(string.Concat(Enumerable.Repeat("<pre>", 10)) + "x");

        // assert
        markdown.Should()
            .Be("x");
    }

    [Theory]
    [InlineData("pre")]
    [InlineData("listing")]
    public void Convert_WhenGuardedAdjacentRunEqualsMaxDepth_ThenConverts(string tag)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        var html = string.Concat(Enumerable.Repeat($"<{tag}>", 10)) + "x" +
                   string.Concat(Enumerable.Repeat($"</{tag}>", 10)) + $"<{tag}>y";

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .NotThrow();
    }

    [Fact]
    public void Convert_WhenAdjacentListingTagsInsidePreExceedMaxDepth_ThenTheParserGuardThrows()
    {
        // arrange
        // The pre renderer does not descend into its children, so only the parser guard can reject this input.
        Converter converter = new(options => options.MaxDepth = 10);
        var html = "<pre>" + string.Concat(Enumerable.Repeat("<listing>", 10)) + "x";

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.InnerException.Should()
            .BeNull();
    }

    [Fact]
    public void Convert_WhenNonPreTokensSeparateGuardedPreTags_ThenEachRunStartsAgainFromOne()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 1);

        // act
        Action action = () => converter.Convert("<pre>x<pre>y");

        // assert
        action.Should()
            .NotThrow();
    }

    [Fact]
    public void Convert_WhenPreEndTagsSeparatePreStartTags_ThenTheyDoNotCountAsAdjacent()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        var html = string.Concat(Enumerable.Repeat("<pre></pre>", 50));

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .NotThrow();
    }

    [Theory]
    [InlineData("<pre>")]
    [InlineData("<listing>")]
    public void Convert_WhenAdjacentPreTagsExceedMaxDepth_ThenThrowsHtmlNestingTooDeepException(string tag)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);

        // act
        Action action = () => converter.Convert(string.Concat(Enumerable.Repeat(tag, 11)) + "x");

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which.MaxDepth.Should()
            .Be(10);
    }

    [Fact]
    public void Convert_WhenPreTagsAreSeparatedByContent_ThenTheyDoNotCountAsAdjacent()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        var html = string.Concat(Enumerable.Repeat("<pre>x", 50));

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .NotThrow();
    }

    [Theory]
    [InlineData("textarea")]
    [InlineData("script")]
    public void Convert_WhenPreTagsAppearAsRawText_ThenTheyAreNotCounted(string container)
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        var html = $"<{container}>{string.Concat(Enumerable.Repeat("<pre>", 3000))}</{container}><p>after</p>";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .EndWith("after");
    }

    [Fact]
    public void Convert_WhenAdjacentTextareaTagsAreRepeated_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        var html = string.Concat(Enumerable.Repeat("<textarea>", 3000)) + "x";

        // act
        Action action = () => converter.Convert(html);

        // assert
        action.Should()
            .NotThrow();
    }

    [Fact]
    public void Convert_WhenAdjacentPreTagsAreWithinMaxDepthOnASmallStack_ThenConverts()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = int.MaxValue);
        var html = string.Concat(Enumerable.Repeat("<pre>", AttackDepth)) + "x";
        var markdown = string.Empty;

        // act
        var caught = CatchOnSmallStack(() => markdown = converter.Convert(html));

        // assert
        caught.Should()
            .BeNull();
        markdown.Should()
            .Be("x");
    }

    // AngleSharp no longer recurses per token, so no HTML reaches this check and it has to be called directly.
    [Fact]
    public void OnToken_WhenStackSpaceIsInsufficient_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        const int maxDepth = 10;
        HtmlToken token = new(HtmlTokenType.Character, TextPosition.Empty, "x");

        // act
        var caught = CatchOnSmallStack(() =>
        {
            ParserNestingGuard.Begin(maxDepth, ParserNestingGuard.MinAllocationLimit);
            RunWithInsufficientStack(() => ParserNestingGuard.OnToken(token, default));
        });

        // assert
        var exception = caught.Should()
            .BeOfType<HtmlNestingTooDeepException>()
            .Subject;
        exception.MaxDepth.Should()
            .Be(maxDepth);
        exception.InnerException.Should()
            .BeOfType<InsufficientExecutionStackException>();
    }

    // Patterns that exercise AngleSharp's insertion-mode reprocessing, foster parenting, foreign content, raw text and
    // adoption agency paths. The parser must not recurse per token, so these must parse on a small stack without the
    // guard. Before AngleSharp 1.11.4, repeating </> overflowed the stack in the tokenizer.
    [Theory]
    [InlineData("<table><tr><td>")]
    [InlineData("<table><caption>")]
    [InlineData("<table>x")]
    [InlineData("<select><option>")]
    [InlineData("<select><table>")]
    [InlineData("<template>")]
    [InlineData("<template><tr>")]
    [InlineData("<frameset><frame>")]
    [InlineData("<svg>")]
    [InlineData("<math><mi>")]
    [InlineData("<svg><foreignObject>")]
    [InlineData("<svg><p>")]
    [InlineData("<textarea></textarea>")]
    [InlineData("<plaintext>")]
    [InlineData("<a><b>")]
    [InlineData("<nobr><nobr>")]
    [InlineData("</p>")]
    [InlineData("</br>")]
    [InlineData("</>")]
    public void Convert_WhenOtherTagPatternsAreRepeatedOnASmallStack_ThenTheParserDoesNotOverflow(string pattern)
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat(pattern, 20_000)) + "x";

        // act
        var caught = ConvertOnSmallStack(converter, html);

        // assert
        (caught is null or HtmlNestingTooDeepException).Should()
            .BeTrue("the input may only exceed the renderer's depth limit, but threw {0}", caught);
    }

    // Before AngleSharp 1.11.4, every --! in a comment made the tokenizer recurse.
    [Fact]
    public void Convert_WhenCommentRepeatsIncorrectEndOnASmallStack_ThenTheParserDoesNotOverflow()
    {
        // arrange
        Converter converter = new();
        var html = $"<!--{string.Concat(Enumerable.Repeat("--!", 20_000))}-->x";
        var markdown = string.Empty;

        // act
        var caught = CatchOnSmallStack(() => markdown = converter.Convert(html));

        // assert
        caught.Should()
            .BeNull();
        markdown.Should()
            .Be("x");
    }

    [Fact]
    public void Convert_WhenPreviousParseWasStoppedByTheGuard_ThenTheAdjacentRunIsReset()
    {
        // arrange
        Converter converter = new(options => options.MaxDepth = 10);
        Action tooDeep = () => converter.Convert(string.Concat(Enumerable.Repeat("<pre>", 11)) + "x");
        tooDeep.Should()
            .Throw<HtmlNestingTooDeepException>();

        // act
        var markdown = converter.Convert(string.Concat(Enumerable.Repeat("<pre>a</pre>", 11)));

        // assert
        markdown.Should()
            .Contain("a");
    }

    [Theory]
    [InlineData("<pre>", 32, 1000, false)]
    [InlineData("<pre>", 33, 1000, true)]
    [InlineData("<listing>", 32, 1000, false)]
    [InlineData("<listing>", 33, 1000, true)]
    [InlineData("<PRE>", 33, 1000, true)]
    [InlineData("<LiStInG>", 33, 1000, true)]
    [InlineData("<pre>", 5, 5, false)]
    [InlineData("<pre>", 6, 5, true)]
    [InlineData("<p>", 1000, 5, false)]
    public void IsRequired_WhenCalled_ThenReturnsWhetherTheCandidateTagCountExceedsTheLimit(string tag, int count,
        int maxDepth, bool expected)
    {
        // arrange
        var html = string.Concat(Enumerable.Repeat(tag, count));

        // act
        var result = ParserNestingGuard.IsRequired(html, maxDepth);

        // assert
        result.Should()
            .Be(expected);
    }

    [Theory]
    [InlineData(20, 12, false)]
    [InlineData(20, 13, true)]
    [InlineData(0, 33, true)]
    public void IsRequired_WhenPreAndListingTagsAreMixed_ThenCountsBoth(int preCount, int listingCount,
        bool expected)
    {
        // arrange
        var html = string.Concat(Enumerable.Repeat("<pre>x", preCount)) +
                   string.Concat(Enumerable.Repeat("<listing>x", listingCount));

        // act
        var result = ParserNestingGuard.IsRequired(html, ConverterOptions.DefaultMaxDepth);

        // assert
        result.Should()
            .Be(expected);
    }

    [Fact]
    public void UnguardedTagLimit_WhenRead_ThenIsThirtyTwo()
    {
        // act
        var limit = ParserNestingGuard.UnguardedTagLimit;

        // assert
        limit.Should()
            .Be(32);
    }

    [Fact]
    public void HtmlNestingTooDeepException_WhenCreated_ThenExposesTheMaxDepthInThePropertyAndMessage()
    {
        // act
        var exception = new HtmlNestingTooDeepException(42);

        // assert
        exception.MaxDepth.Should()
            .Be(42);
        exception.Message.Should()
            .Be("The HTML exceeds the maximum supported nesting depth of 42.");
        exception.InnerException.Should()
            .BeNull();
        exception.Should()
            .BeAssignableTo<InvalidOperationException>();
    }

    [Fact]
    public void HtmlNestingTooDeepException_WhenCreatedWithInnerException_ThenPreservesTheInnerExceptionAndReportsStackExhaustion()
    {
        // arrange
        var inner = new InsufficientExecutionStackException();

        // act
        var exception = new HtmlNestingTooDeepException(7, inner);

        // assert
        exception.MaxDepth.Should()
            .Be(7);
        exception.Message.Should()
            .Be("The HTML is nested too deeply to convert with the available stack space (maximum depth 7).");
        exception.InnerException.Should()
            .BeSameAs(inner);
    }

    // Every level quotes every line again, so the text kept for reuse grows with the square of the depth. These inputs
    // are within the maximum depth, and none of them is larger than 14 KB.
    [Theory]
    [InlineData("", "<blockquote>", 500)]
    [InlineData("<ul><li>", "<blockquote>", 490)]
    [InlineData("", "<blockquote><p><object>", 330)]
    [InlineData("<ul><li>", "<blockquote><p><object>", 330)]
    public void Convert_WhenNestedBlockquotesProduceTooMuchText_ThenThrowsHtmlNestingTooDeepException(string prefix,
        string level, int levels)
    {
        // arrange
        Converter converter = new();
        var html = prefix + string.Concat(Enumerable.Repeat(level, levels)) + Lines(1000);

        // act
        var action = () => converter.Convert(html);

        // assert
        var exception = action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which;
        exception.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
        exception.Message.Should()
            .Be("The HTML produces too much text to convert because its content is nested too deeply (maximum depth 1000).");
        exception.InnerException.Should()
            .BeNull();
    }

    [Fact]
    public void Convert_WhenBlockquotesWithManyLinesAreModeratelyNested_ThenQuotesEveryLineAtEveryLevel()
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat("<blockquote>", 10)) + Lines(1000);
        var expectedLine = string.Concat(Enumerable.Repeat("> ", 10)) + "x";

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Split(Environment.NewLine)
            .Should()
            .HaveCount(1000)
            .And.OnlyContain(line => line == expectedLine);
    }

    // The results retained for this document exceed the limit for short HTML, so it only converts if the limit grows.
    [Fact]
    public void Convert_WhenALargeDocumentIsModeratelyNestedInBlockquotes_ThenConverts()
    {
        // arrange
        Converter converter = new();
        var paragraphs = string.Concat(
            Enumerable.Repeat("<p>An ordinary paragraph of <b>quoted</b> text in a long email thread.</p>", 60_000));
        var html = string.Concat(Enumerable.Repeat("<blockquote>", 10)) + paragraphs;

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Should()
            .StartWith(string.Concat(Enumerable.Repeat("> ", 10)) + "An ordinary paragraph");
    }

    [Fact]
    public void Convert_WhenAListWithManyItemsIsDeeplyNested_ThenConvertsWithinTimeLimit()
    {
        // arrange
        Converter converter = new();
        var html = NestLists(450) + ListItems(5000);
        var stopwatch = Stopwatch.StartNew();

        // act
        var markdown = converter.Convert(html);
        stopwatch.Stop();

        // assert
        var items = markdown.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        items.Should()
            .HaveCount(5450);
        items[^1]
            .Should()
            .Be(new string(' ', 449 * 4) + "*   a");
        stopwatch.Elapsed.Should()
            .BeLessThan(TimeSpan.FromSeconds(2));
    }

    // The elements around the outermost list copy its text again, so the same list is more expensive inside them.
    [Theory]
    [InlineData(0, 450, 30_000)]
    [InlineData(480, 240, 1000)]
    public void Convert_WhenNestedListsProduceTooMuchIndentation_ThenThrowsHtmlNestingTooDeepException(int outerLevels,
        int listLevels, int items)
    {
        // arrange
        Converter converter = new();
        var html = Nest("span", outerLevels, string.Empty) + NestLists(listLevels) + ListItems(items);

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .WithMessage("The HTML produces too much text to convert*");
    }

    [Fact]
    public void Convert_WhenALargeDocumentContainsModeratelyNestedLists_ThenConverts()
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat(NestLists(8) + string.Concat(Enumerable.Repeat("</li></ul>", 8)),
            10_000));

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Should()
            .HaveCount(80_000);
    }

    // The parser reopens the unclosed tags in every paragraph.
    [Theory]
    [InlineData("<p>", "b", 900, "<p>x", 3000)]
    [InlineData("<p>", "font", 900, "<p>x", 3000)]
    [InlineData("<div><p>", "b", 900, "<p>x", 3000)]
    [InlineData("<blockquote><p>", "b", 900, "<p>x", 3000)]
    public void Convert_WhenUnclosedFormattingTagsAreReopenedTooOften_ThenThrowsWithinTimeLimit(string start,
        string tag, int tags, string paragraph, int paragraphs)
    {
        // arrange
        Converter converter = new();
        var html = start + UnclosedTags(tag, tags) + string.Concat(Enumerable.Repeat(paragraph, paragraphs));
        var stopwatch = Stopwatch.StartNew();

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .WithMessage("The HTML describes too many elements to convert. Formatting tags that are not closed, such as " +
                         "<b>, are repeated in every paragraph that follows them.")
            .Which.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
        stopwatch.Elapsed.Should()
            .BeLessThan(TimeSpan.FromSeconds(2));
    }

    // End tags alone can make the parser reopen tags, and so can a single tag that has many attributes.
    [Fact]
    public void Convert_WhenEndTagsReopenFormattingTagsTooOften_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new();
        var html = string.Concat(Enumerable.Repeat("<div>", 3000)) + UnclosedTags("b", 900) +
                   string.Concat(Enumerable.Repeat("x</div>", 3000));

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .WithMessage("The HTML describes too many elements*");
    }

    [Fact]
    public void Convert_WhenAReopenedTagHasManyAttributes_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        Converter converter = new();
        var attributes = string.Concat(Enumerable.Range(0, 2000)
            .Select(index => $" a{index}"));
        var html = $"<p><b{attributes}>" + string.Concat(Enumerable.Repeat("<p>x", 3000));

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .WithMessage("The HTML describes too many elements*");
    }

    [Theory]
    [InlineData("<p>")]
    [InlineData("<blockquote>")]
    public void Convert_WhenNestedFormattingTagsRepeatTooMuchText_ThenThrowsHtmlNestingTooDeepException(string start)
    {
        // arrange
        Converter converter = new();
        var html = start + UnclosedTags("b", 900) + new string('x', 60_000);

        // act
        var action = () => converter.Convert(html);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .WithMessage("The HTML produces too much text to convert*");
    }

    [Fact]
    public void Convert_WhenAnEarlierConversionWasRejected_ThenConvertsUnclosedFormattingTags()
    {
        // arrange
        Converter converter = new();
        var rejected = "<p>" + UnclosedTags("b", 900) + string.Concat(Enumerable.Repeat("<p>x", 3000));
        var action = () => converter.Convert(rejected);
        action.Should()
            .Throw<HtmlNestingTooDeepException>();

        // act
        var markdown = converter.Convert("<p><b>x<p>y");

        // assert
        markdown.ReplaceLineEndings("\n")
            .Should()
            .Be("**x**\n\n**y**");
    }

    [Fact]
    public void Convert_WhenALargeDocumentHasAFewUnclosedFormattingTags_ThenConverts()
    {
        // arrange
        Converter converter = new();
        var html = "<p><font size=2><b><i>" + string.Concat(Enumerable.Repeat("<p>Some ordinary text", 20_000));

        // act
        var markdown = converter.Convert(html);

        // assert
        markdown.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Should()
            .HaveCount(20_000)
            .And.AllBe("***Some ordinary text***");
    }

    [Theory]
    [InlineData(0, 67_108_864)]
    [InlineData(134_217, 67_108_864)]
    [InlineData(134_218, 67_109_000)]
    [InlineData(int.MaxValue, 1_073_741_823_500)]
    public void GetMaxAllocatedBytes_WhenCalled_ThenGrowsWithTheHtmlFromAMinimum(int htmlLength, long expected)
    {
        // act
        var result = ParserNestingGuard.GetMaxAllocatedBytes(htmlLength);

        // assert
        result.Should()
            .Be(expected);
    }

    private static string UnclosedTags(string tag, int count) =>
        string.Concat(Enumerable.Range(0, count)
            .Select(index => $"<{tag} id={index}>"));

    private static string NestLists(int levels) => string.Concat(Enumerable.Repeat("<ul><li>a", levels));

    private static string ListItems(int count) => string.Concat(Enumerable.Repeat("<li>a", count));

    private static string Lines(int count) => string.Concat(Enumerable.Repeat("x<br>", count));

    private static string Nest(string tagName, int depth, string content) =>
        string.Concat(Enumerable.Repeat($"<{tagName}>", depth)) + content;

    private static string NestBlockquotesInsideParagraphs(int levels, string content) =>
        string.Concat(Enumerable.Repeat("<blockquote><p><object>", levels)) + content;

    private static Exception? ConvertOnSmallStack(Converter converter, string html) =>
        CatchOnSmallStack(() => converter.Convert(html));

    private static Exception? CatchOnSmallStack(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                caught = exception;
            }
        }, 256 * 1024);
        thread.Start();
        thread.Join();

        return caught;
    }

    private static void RunWithInsufficientStack(Action action)
    {
        // Uses up stack space, and keeps the compiler from turning the recursion into a loop.
        Span<byte> padding = stackalloc byte[1024];
        padding.Fill(1);

        if (RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            RunWithInsufficientStack(action);
        }
        else
        {
            action();
        }
    }

    private sealed class GuardedTagRenderer : IHtmlTagRenderer
    {
        public string TagName => "mark";

        public string Render(IElement element, HtmlTagRenderingContext context)
        {
            try
            {
                return context.RenderChildren(element);
            }
            catch (HtmlNestingTooDeepException)
            {
                return "[too deep]";
            }
        }
    }
}