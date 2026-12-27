using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AngleSharp.Html.Parser;
using Html2Markdown.Observability;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace Html2Markdown.Test.Renderers;

using Html2Markdown.Renderers;

[Collection(nameof(MarkdownRendererTests))]
public class MarkdownRendererTests
{
    private readonly HtmlParser _parser = new();

    [Theory]
    [InlineData("<strong>Hello World</strong>", "strong")]
    [InlineData("<p>Hello World</p>", "p")]
    [InlineData("<em>Hello World</em>", "em")]
    [InlineData("<a href=\"https://example.com\">Hello World</a>", "a")]
    [InlineData("<u>Hello World</u>", "u")]
    public void RenderChildren_WhenCalledWithSingleElement_ThenShouldRecordRenderTagActivity(string html,
        string expectedTagName)
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var exportedActivities = new List<Activity>();
        using var listener = CreateMessagingActivityListener(exportedActivities);
        using var parentActivity = CreateParentActivity();
        var document = _parser.ParseDocument(html);
        var parentActivityId = parentActivity.Id;

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        exportedActivities.Should()
            .ContainSingle(activity =>
                activity.OperationName == $"Render {expectedTagName}" && activity.ParentId == parentActivityId);
    }

    [Fact]
    public void RenderChildren_WhenCalledWithMultipleElements_ThenShouldRecordRenderTagActivities()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var exportedActivities = new List<Activity>();
        using var listener = CreateMessagingActivityListener(exportedActivities);
        using var parentActivity = CreateParentActivity();
        const string html = "<p>Hello World</p><strong>Hello World</strong><em>Hello World</em>";
        var document = _parser.ParseDocument(html);
        var parentActivityId = parentActivity.Id;

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        exportedActivities.Should()
            .Contain(activity =>
                activity.OperationName == "Render p" && activity.ParentId == parentActivityId);

        exportedActivities.Should()
            .Contain(activity =>
                activity.OperationName == "Render strong" && activity.ParentId == parentActivityId);

        exportedActivities.Should()
            .Contain(activity =>
                activity.OperationName == "Render em" && activity.ParentId == parentActivityId);
    }

    [Fact]
    public void RenderChildren_WhenCalledWithMultipleNestedElements_ThenShouldRecordRenderTagActivities()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var exportedActivities = new List<Activity>();
        using var listener = CreateMessagingActivityListener(exportedActivities);
        using var parentActivity = CreateParentActivity();
        const string html = "<p>Hello <strong>World</strong></p>";
        var document = _parser.ParseDocument(html);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        exportedActivities.Should()
            .Contain(activity =>
                activity.OperationName == "Render p");

        exportedActivities.Should()
            .Contain(activity =>
                activity.OperationName == "Render strong");
    }

    [Fact]
    public void RenderChildren_WhenCalledWithMultipleNestedElements_ThenParentIdShouldMatchTheParentInTheHierarchy()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var exportedActivities = new List<Activity>();
        using var listener = CreateMessagingActivityListener(exportedActivities);
        using var parentActivity = CreateParentActivity();
        const string html = "<p>Hello <strong>World</strong></p>";
        var document = _parser.ParseDocument(html);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var pActivity = exportedActivities.FirstOrDefault(activity => activity.OperationName == "Render p");
        var strongActivity = exportedActivities.FirstOrDefault(activity => activity.OperationName == "Render strong");

        pActivity.Should()
            .NotBeNull();
        strongActivity.Should()
            .NotBeNull();

        strongActivity!.ParentId.Should()
            .Be(pActivity!.Id);
    }

    [Theory]
    [InlineData("<strong>Hello World</strong>")]
    [InlineData("<p>Hello World</p>")]
    [InlineData("<em>Hello World</em>")]
    [InlineData("<a href=\"https://example.com\">Hello World</a>")]
    [InlineData("<u>Hello World</u>")]
    public void RenderChildren_WhenCalledWithSingleElement_ThenCounterShouldHaveSingleCount(string html)
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var document = _parser.ParseDocument(html);
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurement = collector.GetMeasurementSnapshot();
        measurement.Count.Should()
            .Be(1);
    }

    [Fact]
    public void RenderChildren_WhenCalledWithMultipleElements_ThenCounterShouldHaveCorrectCount()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        const string html = "<p>Hello World</p><strong>Hello World</strong><em>Hello World</em>";
        var document = _parser.ParseDocument(html);
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurement = collector.GetMeasurementSnapshot();
        measurement.Count.Should()
            .Be(3);
    }

    [Fact]
    public void RenderChildren_WhenCalledWithMultipleNestedElements_ThenCounterShouldHaveCorrectCount()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        const string html = "<p>Hello <strong>World</strong></p>";
        var document = _parser.ParseDocument(html);
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurement = collector.GetMeasurementSnapshot();
        measurement.Count.Should()
            .Be(2);
    }

    [Fact]
    public void RenderChildren_WhenCalledWithNestedUnknownElements_ThenRendersAllDescendantsWithoutChangingOutput()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        const string html = "<article><section>Hello <strong>World</strong></section></article>";
        var document = _parser.ParseDocument(html);

        // act
        var result = sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        result.Should()
            .Be("Hello **World**");
    }

    private static ActivityListener CreateMessagingActivityListener(List<Activity> exportedActivities)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = static source => source.Name == ActivityConfig.ServiceName,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = static (ref ActivityCreationOptions<string> _) =>
                ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = exportedActivities.Add
        };

        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private static Activity CreateParentActivity()
    {
        var activity = new Activity("Parent");
        activity.SetIdFormat(ActivityIdFormat.W3C);
        activity.Start();
        return activity;
    }

    [Fact]
    public void MarkdownRenderer_Constructor_WhenCustomTagRenderersIsNull_ThenThrowsArgumentNullException()
    {
        System.Action action = () => _ = new MarkdownRenderer(null!, false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        action.Should()
            .Throw<System.ArgumentNullException>()
            .WithParameterName("customTagRenderers");
    }

    [Fact]
    public void MarkdownRenderer_Constructor_WhenCustomTagRenderersContainsNull_ThenThrowsArgumentNullException()
    {
        System.Action action = () => _ = new MarkdownRenderer([null!], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        action.Should()
            .Throw<System.ArgumentNullException>()
            .WithParameterName("renderer");
    }

    [Fact]
    public void RenderChildren_WhenCalled_ThenCounterShouldRecordCorrectTags()
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var document = _parser.ParseDocument("<strong>Hello</strong>");
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurements = collector.GetMeasurementSnapshot();
        measurements.Should()
            .HaveCount(1);
        measurements[0]
            .Value.Should()
            .Be(1);
        measurements[0]
            .Tags["tag"]
            .Should()
            .Be("strong");
    }

    // Each level is three elements deep, so the maximum depth is only just enough. Results that exactly fit must be reused.
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(12)]
    public void RenderChildren_WhenBlockquotesAreNestedInsideParagraphs_ThenRenderedElementsGrowLinearly(int levels)
    {
        // arrange
        MarkdownRenderer sut = new([], false, 3 * levels, ConverterOptions.DefaultMaxAddedTableCells);
        var html = string.Concat(Enumerable.Repeat("<blockquote><p><object>", levels)) + "x";
        var document = _parser.ParseDocument(html);
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurement = collector.GetMeasurementSnapshot();
        measurement.Count.Should()
            .Be(7 * levels - 2);
    }

    // The indentation of a list depends on its depth, so a blockquote is rendered once for each list depth it is reached
    // with. That makes the growth quadratic, but it must not multiply with every level.
    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    public void
        RenderChildren_WhenBlockquotesAndListsAreNestedInsideParagraphs_ThenRenderedElementsDoNotMultiplyPerLevel(
            int levels)
    {
        // arrange
        MarkdownRenderer sut = new([], false, ConverterOptions.DefaultMaxDepth,
            ConverterOptions.DefaultMaxAddedTableCells);
        var html = string.Concat(Enumerable.Repeat("<blockquote><p><object><ul><li>", levels)) + "x";
        var document = _parser.ParseDocument(html);
        using var collector = new MetricCollector<int>(ActivityConfig.RenderedElementsCounter);

        // act
        sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        var measurement = collector.GetMeasurementSnapshot();
        measurement.Count.Should()
            .BeLessThanOrEqualTo(5 * levels * levels);
    }

    [Fact]
    public void RenderOnce_WhenResultsTogetherEqualTheNestedTextLimit_ThenReturnsThem()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var elements = ParseParagraphs();
        sut.RenderOnce(elements[0], ConversionContext.Default, () => "123456");

        // act
        var markdown = sut.RenderOnce(elements[1], ConversionContext.Default, () => "7890");

        // assert
        markdown.Should()
            .Be("7890");
    }

    [Fact]
    public void RenderOnce_WhenResultsTogetherExceedTheNestedTextLimit_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var elements = ParseParagraphs();
        sut.RenderOnce(elements[0], ConversionContext.Default, () => "123456");

        // act
        var action = () => sut.RenderOnce(elements[1], ConversionContext.Default, () => "78901");

        // assert
        var exception = action.Should()
            .Throw<HtmlNestingTooDeepException>()
            .Which;
        exception.MaxDepth.Should()
            .Be(ConverterOptions.DefaultMaxDepth);
        exception.Message.Should()
            .StartWith("The HTML produces too much text to convert");
    }

    [Fact]
    public void RenderOnce_WhenAResultIsReused_ThenItCountsOnceTowardsTheNestedTextLimit()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var elements = ParseParagraphs();
        for (var i = 0; i < 5; i++)
        {
            sut.RenderOnce(elements[0], ConversionContext.Default, () => "123456");
        }

        // act
        var markdown = sut.RenderOnce(elements[1], ConversionContext.Default, () => "7890");

        // assert
        markdown.Should()
            .Be("7890");
    }

    [Fact]
    public void RenderOnce_WhenTheNestedTextLimitWasAlreadyExceeded_ThenThrowsWithoutRendering()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var elements = ParseParagraphs();
        var exceedLimit = () => sut.RenderOnce(elements[0], ConversionContext.Default, () => "12345678901");
        exceedLimit.Should()
            .Throw<HtmlNestingTooDeepException>();
        var hasRendered = false;

        // act
        var action = () => sut.RenderOnce(elements[1], ConversionContext.Default, () =>
        {
            hasRendered = true;
            return string.Empty;
        });

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
        hasRendered.Should()
            .BeFalse();
    }

    [Theory]
    [InlineData(0, 50_000_000)]
    [InlineData(1_666_666, 50_000_000)]
    [InlineData(1_666_667, 50_000_010)]
    [InlineData(int.MaxValue, 64_424_509_410)]
    public void GetMaxNestedText_WhenCalled_ThenGrowsWithLargeHtmlOnly(int htmlLength, long expected)
    {
        // act
        var limit = MarkdownRenderer.GetMaxNestedText(htmlLength);

        // assert
        limit.Should()
            .Be(expected);
    }

    [Fact]
    public void RenderChildren_WhenListIndentationAndEarlierResultsTogetherEqualTheNestedTextLimit_ThenRendersTheList()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var document = _parser.ParseDocument(NestedList);
        sut.RenderOnce(document.Body!, ConversionContext.Default, () => "123456");

        // act
        var markdown = sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        markdown.Should()
            .Contain("    *   b");
    }

    [Fact]
    public void
        RenderChildren_WhenListIndentationAndEarlierResultsTogetherExceedTheNestedTextLimit_ThenThrowsHtmlNestingTooDeepException()
    {
        // arrange
        var sut = CreateWithNestedTextLimit(10);
        var document = _parser.ParseDocument(NestedList);
        sut.RenderOnce(document.Body!, ConversionContext.Default, () => "1234567");

        // act
        var action = () => sut.RenderChildren(document.Body!, ConversionContext.Default);

        // assert
        action.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    [Theory]
    [InlineData("<p><b>x</b></p>")]
    [InlineData("<blockquote><b>x</b></blockquote>")]
    public void RenderChildren_WhenWrappedTextEqualsOrExceedsTheNestedTextLimit_ThenOnlyThrowsWhenItExceedsIt(string html)
    {
        // arrange
        var document = _parser.ParseDocument(html);

        // act
        var atLimit = () => CreateWithNestedTextLimit(5)
            .RenderChildren(document.QuerySelector("p, blockquote")!, ConversionContext.Default);
        var overLimit = () => CreateWithNestedTextLimit(4)
            .RenderChildren(document.QuerySelector("p, blockquote")!, ConversionContext.Default);

        // assert
        atLimit.Should()
            .NotThrow();
        overLimit.Should()
            .Throw<HtmlNestingTooDeepException>();
    }

    // The inner item is indented by four spaces.
    private const string NestedList = "<ul><li>a<ul><li>b</li></ul></li></ul>";

    private static MarkdownRenderer CreateWithNestedTextLimit(long maxNestedText) =>
        new([], false, ConverterOptions.DefaultMaxDepth, ConverterOptions.DefaultMaxAddedTableCells,
            maxNestedText);

    private List<AngleSharp.Dom.IElement> ParseParagraphs() =>
        [.. _parser.ParseDocument("<p>a</p><p>b</p>").QuerySelectorAll("p")];
}