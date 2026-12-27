using AngleSharp.Html.Parser;

namespace Html2Markdown.Test;

public class FormattingTagScannerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("no tags")]
    [InlineData("<p>x<div>y</p></b></div>")]
    [InlineData("<b>x</b>")]
    [InlineData("<B>x</b><p>y")]
    [InlineData("<b></b><i></i>")]
    [InlineData("<a>x</a><big>x</big><code>x</code><em>x</em><font>x</font><i>x</i><nobr>x</nobr><s>x</s>")]
    [InlineData("<small>x</small><strike>x</strike><strong>x</strong><tt>x</tt><u>x</u>")]
    [InlineData("<b><i>x</i> <span>y</span></b>")]
    [InlineData("<b>x<br>y<br />z<img src=\"a\"></b>")]
    [InlineData("<a href=\"u?a=1&b=>\" class='c d' id=e download>x</a>")]
    [InlineData("<a\n\thref=/x/>y</a>")]
    [InlineData("<a href=\"\">x</a>")]
    [InlineData("<b><i><u><s><em><tt><big><small>x</small></big></tt></em></s></u></i></b>")]
    public void MayReopenTags_WhenEveryFormattingTagIsPlainlyClosed_ThenReturnsFalse(string html)
    {
        // act
        var result = FormattingTagScanner.MayReopenTags(html);

        // assert
        result.Should()
            .BeFalse();
    }

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    [InlineData("big")]
    [InlineData("code")]
    [InlineData("em")]
    [InlineData("font")]
    [InlineData("i")]
    [InlineData("nobr")]
    [InlineData("s")]
    [InlineData("small")]
    [InlineData("strike")]
    [InlineData("strong")]
    [InlineData("tt")]
    [InlineData("u")]
    public void MayReopenTags_WhenAFormattingTagIsNotClosed_ThenReturnsTrue(string tag)
    {
        // arrange
        var html = $"<p><{tag}>x<p>y";

        // act
        var result = FormattingTagScanner.MayReopenTags(html);

        // assert
        result.Should()
            .BeTrue();
        CountReopenedTags(html, tag)
            .Should()
            .Be(1);
    }

    [Theory]
    [InlineData("<b><p>x</p></b>")]
    [InlineData("<b><i>x</b></i>")]
    [InlineData("<b>x</b >")]
    [InlineData("<b>x</b")]
    [InlineData("<b")]
    [InlineData("<b>1 < 2</b>")]
    [InlineData("<b><!-- </b> --></b>")]
    [InlineData("<b x=\"<b>\"></b>")]
    [InlineData("<b x='<b>'></b>")]
    [InlineData("<b x=\"></b>")]
    [InlineData("<b a\" x=\"></b>\">")]
    [InlineData("<b a==\" x=\"></b>\">")]
    [InlineData("<b a=b=\" x=\"></b>\">")]
    [InlineData("<b =\" x=\"></b>\">")]
    [InlineData("<b a=\"b\"c></b>")]
    [InlineData("<b a=></b>")]
    [InlineData("<b a=\"<></b>\">")]
    [InlineData("<b a='<></b>'>")]
    [InlineData("<b a")]
    [InlineData("<b a=")]
    [InlineData("<b a=b")]
    [InlineData("<b a=\"b")]
    [InlineData("<b ")]
    [InlineData("<b-x></b-x>")]
    [InlineData("<a><b><a>x</a></b></a>")]
    [InlineData("<nobr><b><nobr>x</nobr></b></nobr>")]
    [InlineData("<b><i><u><s><em><tt><big><small><strong>x</strong></small></big></tt></em></s></u></i></b>")]
    public void MayReopenTags_WhenTheHtmlIsNotRecognised_ThenReturnsTrue(string html)
    {
        // act
        var result = FormattingTagScanner.MayReopenTags(html);

        // assert
        result.Should()
            .BeTrue();
    }

    // AngleSharp does not report the elements that it reopens.
    private static int CountReopenedTags(string html, string tag)
    {
        var reported = 0;
        HtmlParser parser = new(new HtmlParserOptions
        {
            OnCreated = (element, _) => reported += element.LocalName == tag ? 1 : 0
        });

        return parser.ParseDocument(html)
            .QuerySelectorAll(tag)
            .Length - reported;
    }
}
