# Migrating from Html2Markdown 8 to 9

Html2Markdown 9 changes how a `Converter` is configured, drops support for
.NET 8, and adds nullable reference type annotations to the public API. The
conversion pipeline and its output are unchanged. This is a breaking release.

## Update the package

Update the `Html2Markdown` package reference to version 9.x.

```xml
<PackageReference Include="Html2Markdown" Version="9.*" />
```

Or, with the .NET CLI:

```pwsh
dotnet add package Html2Markdown --version 9.*
```

## Target a supported framework

Version 9 targets .NET 9, .NET 10, and .NET 11. Projects that target .NET 8
must move to a supported framework before upgrading.

## Configure the converter with a delegate

Version 8 configured a `Converter` by passing it a `ConverterOptions` instance.

```csharp
var options = new ConverterOptions { ConvertTables = true, MaxDepth = 2000 };
options.TagRenderers.Add(new MarkTagRenderer());

var converter = new Converter(options);
```

Version 9 removes the `Converter(ConverterOptions)` constructor. Pass a
delegate that configures the options instead. The converter creates the
options, runs the delegate once when it is constructed, and validates the
result exactly as before.

```csharp
var converter = new Converter(options =>
{
    options.ConvertTables = true;
    options.MaxDepth = 2000;
    options.TagRenderers.Add(new MarkTagRenderer());
});
```

A single setting fits on one line:

```csharp
var converter = new Converter(options => options.ConvertTables = true);
```

`ConverterOptions.MaxDepth` and `ConverterOptions.ConvertTables` now have
public setters, rather than `init` accessors, so that the delegate can set them.

### Default options

Code that uses the parameterless constructor needs no source change. Omitting
the delegate, or passing `null`, uses the default options.

```csharp
var converter = new Converter();
```

The parameterless constructor has been replaced by one with an optional
parameter, so assemblies compiled against version 8 must be recompiled.

### Sharing configuration

A `ConverterOptions` instance can no longer be built once and passed to several
converters. Move shared configuration into a method and pass that method as the
delegate.

```csharp
static void ConfigureMarkdown(ConverterOptions options)
{
    options.ConvertTables = true;
    options.TagRenderers.Add(new MarkTagRenderer());
}

var converter = new Converter(ConfigureMarkdown);
```

## Review nullable warnings

The library now enables nullable reference types, so its public API carries
null annotations. Projects that enable nullable reference types may see new
compiler warnings where they pass possibly-null values to Html2Markdown, for
example to `Converter.Convert` or `HtmlTagRenderingContext.RenderChildren`.
These members already threw `ArgumentNullException` for `null` in version 8;
the annotations only surface that requirement at compile time.

## Empty tables rendered directly

`MarkdownTableTagRenderer.Render` now returns an empty string, rather than
`null`, for a table with no cells and no caption. This only affects code that
calls the renderer directly; `Converter` output is unchanged.

## Validate before deployment

Run representative HTML through version 9 and compare the resulting Markdown
with the output from version 8. Output should be identical; any difference is
worth reporting as an issue.
