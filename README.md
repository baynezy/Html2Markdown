# HTML2Markdown

Converts HTML to [Markdown](http://daringfireball.net/projects/markdown/syntax).

---

![Html2Markdown](https://cloud.githubusercontent.com/assets/1049999/11505182/0480ad76-9841-11e5-8a62-126d4b7c03be.png)

## Build Status

| Branch    | Status                                                                                                                                                                                              |
|-----------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `master`  | [![master](https://github.com/baynezy/Html2Markdown/actions/workflows/branch-master.yml/badge.svg?branch=master)](https://github.com/baynezy/Html2Markdown/actions/workflows/branch-master.yml)     |
| `develop` | [![develop](https://github.com/baynezy/Html2Markdown/actions/workflows/branch-develop.yml/badge.svg?branch=develop)](https://github.com/baynezy/Html2Markdown/actions/workflows/branch-develop.yml) |

[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=baynezy_Html2Markdown&metric=coverage)](https://sonarcloud.io/summary/new_code?id=baynezy_Html2Markdown)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=baynezy_Html2Markdown&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=baynezy_Html2Markdown)

## Support

This project will currently convert the following HTML tags:-

- `<a>`
- `<strong>`
- `<b>`
- `<em>`
- `<i>`
- `<br>`
- `<code>`
- `<h1>`
- `<h2>`
- `<h3>`
- `<h4>`
- `<h5>`
- `<h6>`
- `<blockquote>`
- `<img>`
- `<hr>`
- `<p>`
- `<pre>`
- `<ul>`
- `<ol>`

The converter preserves the original HTML for `<div>`, `<table>`, `<iframe>`, and
`<canvas>` elements, including their contents. Set `ConverterOptions.ConvertTables`
to convert supported tables to GitHub-Flavoured Markdown instead.

## Installing via NuGet

[![NuGet version](https://badge.fury.io/nu/Html2Markdown.svg)](http://badge.fury.io/nu/Html2Markdown)

```pwsh
    Install-Package Html2Markdown
```

## Usage

### Strings

```csharp
var html = "Something to <strong>convert</strong>";
var converter = new Converter();
var markdown = converter.Convert(html);
```

### Files

```csharp
var path = "file.html";
var converter = new Converter();
var markdown = converter.ConvertFile(path);
```

### Custom tags

Register tag renderers when you need to add support for an unsupported tag or
replace the default behaviour for a supported tag. Custom renderers receive the
current HTML element and a rendering context that can render child nodes through
the active renderer set.

```csharp
using AngleSharp.Dom;
using Html2Markdown;

var converter = new Converter(options => options.TagRenderers.Add(new MarkTagRenderer()));
var markdown = converter.Convert("<mark>highlighted</mark>");

public sealed class MarkTagRenderer : IHtmlTagRenderer
{
    public string TagName => "mark";

    public string Render(IElement element, HtmlTagRenderingContext context)
    {
        return $"=={context.RenderChildren(element)}==";
    }
}
```

If a custom renderer uses the same `TagName` as a built-in renderer, the custom
renderer replaces the built-in behaviour for that tag. Tag names are matched
case-insensitively, and the configuration delegate runs once, when the `Converter` is constructed.

### Tables

Tables are preserved as raw HTML by default. Enable GitHub-Flavoured Markdown
table conversion when needed:

```csharp
var converter = new Converter(options => options.ConvertTables = true);
var markdown = converter.Convert("<table><tr><th>Name</th></tr><tr><td>Sam</td></tr></table>");
```

Enabled conversion creates a GitHub-Flavoured Markdown pipe table. It supports
headers, `align="left"`, `align="center"`, and `align="right"`, plus `rowspan`
and `colspan`; spanned positions are represented by empty Markdown cells.
Tables without a header use an empty synthetic header, and captions are emitted
after the table. Tables with multiline cell content remain raw HTML because they
cannot be represented safely as a Markdown table.

To protect the host process from tables that are small in HTML but enormous when
expanded, one conversion adds at most `ConverterOptions.MaxAddedTableCells` empty
cells (10,000 by default) for spans and for rows that are shorter than the widest
one. A table that needs more than remains of this allowance is kept as raw HTML.
Cells that are present in the HTML do not count, so large tables are still
converted.

```csharp
var converter = new Converter(options =>
{
    options.ConvertTables = true;
    options.MaxAddedTableCells = 50_000;
});
```

The value must be between 0 and 100,000, otherwise the `Converter` constructor
throws an `ArgumentOutOfRangeException`. Use 0 to convert only tables that need no
added cells. A higher value lets untrusted HTML use more memory, so raise it only
if you need to convert tables with unusually large spans.

### Nesting depth

To protect the host process from running out of stack space, elements may be
nested at most `ConverterOptions.MaxDepth` levels deep (1000 by default).
Deeper HTML, or HTML that would exhaust the available stack space, causes
`Convert` to throw an `HtmlNestingTooDeepException`. Catch it when converting
untrusted HTML, and raise the limit only if you need to convert unusually deep
documents. The HTML parser is also protected against input that would otherwise
overflow its stack, and such input fails the same way.

`Convert` throws the same exception when nested content, such as blockquotes with
many lines or lists with many items, would produce so much text that it could
exhaust the memory of the host process. The same applies to HTML that describes too
many elements, for example because formatting tags such as `<b>` are not closed and
are therefore repeated in every later paragraph. These limits grow with the size of
the HTML, so large documents with ordinary nesting still convert. Each conversion
has its own limits, so also restrict the size of untrusted HTML, particularly if
you convert many documents at the same time:

```csharp
var converter = new Converter(options => options.MaxDepth = 2000);

try
{
    var markdown = converter.Convert(untrustedHtml);
}
catch (HtmlNestingTooDeepException)
{
    // Reject the input.
}
```

### Observability

The library emits OpenTelemetry-compatible traces and metrics through the built-in
.NET diagnostics APIs, so no additional package reference is required. Telemetry is
only collected when your application subscribes to it.

Both the `ActivitySource` and the `Meter` are named `Html2Markdown`, which is
exposed as `Html2Markdown.Observability.ActivityConfig.ServiceName`.

| Signal | Name                     | Details                                                                                     |
|--------|--------------------------|---------------------------------------------------------------------------------------------|
| Trace  | `Render <tag>`           | An activity is started for each HTML element that is rendered, for example `Render strong`. |
| Metric | `html.elements.rendered` | Counter of rendered HTML elements, tagged with `tag` (the element's local name, e.g. `p`).  |

Subscribe with the OpenTelemetry SDK:

```csharp
using Html2Markdown.Observability;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(ActivityConfig.ServiceName))
    .WithMetrics(metrics => metrics.AddMeter(ActivityConfig.ServiceName));
```

### Documentation

[Library Documentation](https://baynezy.github.io/Html2Markdown/)

### Migrating from version 8

Version 9 is a breaking release. Read the [version 8 to 9 migration guide](MIGRATION-8-TO-9.md)
before upgrading.

### Migrating from version 7

Version 8 is a breaking release. Read the [version 7 to 8 migration guide](MIGRATION-7-TO-8.md)
before upgrading.

## Try it

This library is showcased at [http://html2markdown.bayn.es](http://html2markdown.bayn.es).

## Contributing

[For those interested in contributing then please read the guidelines](CONTRIBUTING.md)

## License

This project is licensed under [Apache License 2.0](http://www.apache.org/licenses/LICENSE-2.0).