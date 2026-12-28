# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [9.1.1.28] - 2026-12-28

### Security

- Upgraded AngleSharp from 1.11.3 to 1.11.4, which fixes a stack overflow that crashed the process when the HTML repeated
  `</>`, or `--!` in a comment, many times.

### Changed

- AngleSharp 1.11.4 follows newer parsing rules, which changes the Markdown for some HTML: links, paragraphs and
  horizontal rules inside a `<select>` are kept along with the options after them, `<search>` starts a new block, and
  `<isindex>` no longer adds a prompt and horizontal rules.
- Adjacent `<pre>` tags no longer use up the stack while parsing, so with a high `ConverterOptions.MaxDepth` they are
  converted instead of throwing an `HtmlNestingTooDeepException`. The default options still reject more than 1,000.

## [9.1.0.27] - 2026-12-27

### Added

- `ConverterOptions.MaxAddedTableCells` (default 10,000, at most 100,000) to configure how many cells that are not in the
  HTML one conversion may add to its tables. A value outside the range 0 to 100,000 throws an
  `ArgumentOutOfRangeException` when the `Converter` is constructed (#942).

### Security

- Fixed nested blockquotes, and nested tables when `ConverterOptions.ConvertTables` is enabled, retaining memory that
  grows with the square of their depth, which let a document of about 11 KB use about 1 GB. The text that one conversion
  retains is now limited, and exceeding the limit throws an `HtmlNestingTooDeepException`. The Markdown output of other
  documents is unchanged (GHSA-4xjg-9jm9-h85v).
- Fixed deeply nested lists with many items copying their text again at every level, which let a document of about 29 KB
  allocate 48 GB in total and occupy a CPU core for over 10 seconds. Nested lists are now written once, and their
  indentation counts towards the same limit on nested text. The Markdown output of other documents is unchanged
  (GHSA-mqmr-9h39-hpj2).
- Fixed unclosed formatting tags, such as `<b>`, multiplying the size of the document, which let about 21 KB of HTML use
  1.3 GB of memory and occupy a CPU core for over 10 seconds. The parser repeats such tags in every later paragraph.
  `Convert` now throws an `HtmlNestingTooDeepException` when parsing would use too much memory, or when nested
  formatting would repeat too much text. The Markdown output of other documents is unchanged (GHSA-8g2x-5ffq-vcch).

### Changed

- Avoid allocating an intermediate string when indenting list items (#925).
- Use `List<string>` directly when rendering Markdown table separators to avoid unnecessary interface dispatch (#926).
- Removed the SonarCloud S127 loop counter warning from file newline normalisation without changing its behaviour (#924).
- Disabled generation of the Fluent Assertions AI agent skill (`.agents/skills/fluentassertions`) during build and
  removed it from the repository (#928).

### Fixed

- Allow the test AppHost to build with Aspire 17 by enabling its required CLI bundle.
- An `<li>` that is not inside a list no longer makes the conversion throw an `ArgumentOutOfRangeException`. It is now
  rendered as an unindented bullet.

## [9.0.3.48] - 2026-12-27

### Security

- Fixed unbounded memory use when converting tables with large `colspan` or `rowspan` values, or with rows of very uneven
  length, which let a table of about 50 bytes exhaust the memory of the host process when `ConverterOptions.ConvertTables`
  is enabled. One conversion now adds at most 10,000 cells that are not in the HTML, and a table that needs more is kept
  as raw HTML. Rows with many cells no longer take quadratic time to convert (GHSA-4rxv-84vr-v56q). Thanks to Ief
  (@iefken) for reporting.

### Fixed

- Allow the test AppHost to build with Aspire 17 by enabling its required CLI bundle.

## [9.0.2.46] - 2026-12-27

### Security

- Fixed nested blockquotes taking exponential time to convert when each one is inside the paragraph of the one around it,
  which let a document of less than 1 KB occupy a CPU core indefinitely. Each blockquote is now rendered once per context
  and the result reused; the Markdown output and the nesting accepted by `ConverterOptions.MaxDepth` are unchanged
  (GHSA-x4vc-6qrq-362f). Thanks to Ief (@iefken) for reporting.

## [9.0.1.44] - 2026-12-27

### Security

- Fixed an uncatchable stack overflow that crashed the host process when converting deeply nested `<em>`, `<i>`,
  `<strong>`, or `<b>` tags inside a blockquote paragraph. These tags now count towards `ConverterOptions.MaxDepth`, and
  exceeding it, or the available stack space, throws a catchable `HtmlNestingTooDeepException` (GHSA-4jmc-v4r8-qjrx).
  Thanks to Ief (@iefken) for reporting.

## [9.0.0.26] - 2026-12-21

### Changed

- **Breaking:** `Converter` is now configured with a delegate, `new Converter(options => options.ConvertTables = true)`,
  replacing the `Converter(ConverterOptions)` constructor. Passing no delegate, or `null`, uses the default options, so
  `new Converter()` still compiles, but code built against an earlier version must be recompiled.
  `ConverterOptions.MaxDepth` and `ConverterOptions.ConvertTables` now have public setters instead of `init` accessors
  so that the delegate can set them. See the [version 8 to 9 migration guide](MIGRATION-8-TO-9.md).
- Added .NET 11 support and dropped .NET 8 support; test projects and workflows now use .NET 11 (#907).
- Audited AngleSharp 1.11.1 for recursive parse paths other than adjacent `<pre>`/`<listing>` start tags; none were
  found, so the parser guard is unchanged, and regression tests now cover the other risky tag patterns (#909).
- Moved the Aspire AppHost SDK version to `global.json` so Dependabot can track it (#917).
- Updated FluentAssertions from 8.0.0-alpha.1 to 8.12.0 (#917).
- Enabled nullable reference types across all projects via a shared `Directory.Build.props`, with nullable warnings
  treated as errors; the library's public API is now null-annotated. `MarkdownTableTagRenderer.Render` now returns an
  empty string rather than `null` for a table with no cells and no caption.

### Fixed

- Resolved SonarCloud code smells S3236 and CA1859 in `Converter` and `AbstractListRenderer`. The
  `ArgumentOutOfRangeException` thrown for a non-positive `MaxDepth` now explains that it must be greater than zero.
- Rows of nested tables are no longer treated as rows of the outer table when `ConvertTables` is enabled. Previously this could change the outer table's header and columns, and made deeply nested tables take exponential time to convert (#910).
- Deeply nested ordered lists inside other elements no longer take quadratic time to convert, because each list item's content is now rendered once (#910).

## [8.1.6.25] - 2026-12-16

### Changed

- Upgraded Stryker.NET to 5.2.0 for mutation testing (#896).

### Fixed

- Updated the Dependabot PR test workflow to use the non-privileged `pull_request` event on public repositories.
- `HtmlNestingTooDeepException` is thrown again for deeply nested HTML after AngleSharp 1.11.1 began silently capping parser depth at 512.

## [8.1.5.39] - 2026-12-15

### Added

- `ConverterOptions.MaxDepth` (default 1000) to limit how deeply nested HTML elements may be, and
  `HtmlNestingTooDeepException`, which is thrown when the limit is exceeded (GHSA-98hj-hxm2-gpx6)

### Security

- Fixed an uncatchable stack overflow that crashed the host process when converting deeply nested HTML, including
  nesting inside lists, `<pre>`, and `<code>`, and directly adjacent `<pre>` or `<listing>` tags that crashed the HTML
  parser. Nesting beyond `ConverterOptions.MaxDepth`, or beyond the available stack space, now throws a catchable
  `HtmlNestingTooDeepException` (GHSA-98hj-hxm2-gpx6). Thanks to Zachariah Mithani (@zachariah-mithani, AploSec) for
  reporting.

## [8.1.4.36] - 2026-12-10

## [8.1.3.34] - 2026-12-10

### Added

- Security policy and reporting instructions (#887)

## [8.1.2.24] - 2026-10-16

## [8.1.1.23] - 2026-10-04

## [8.1.0.22] - 2026-09-09

### Added

- Added targeted unit tests to kill surviving mutants in Stryker mutation testing, covering `ConversionContext` state
  logic, `ActivityConfig` observability metadata, trailing carriage return line ending standardisation, multiple custom
  tag renderers, and edge cases in list and blockquote rendering. (#820)

### Changed

- Pre-sized `MarkdownFormatting.NormaliseBlockWhitespace` using the input length after its no-newline fast path to
  reduce resizing overhead when normalising large Markdown documents (#817)
- Pooled `StringBuilder` instances in `MarkdownRenderer.RenderChildren` to reduce short-lived allocations when rendering
  deeply nested HTML trees (#810)
- Optimised `MarkdownFormatting.CollapseWhitespace` to collapse whitespace without `string.Split`, reducing heap
  allocations on a hot rendering path (#818)
- Optimised `Converter.StandardiseWhitespace` to normalise line endings in a single pass instead of three sequential
  `string.Replace` calls, reducing allocations when converting large HTML files (#808)
- Removed the LINQ `Where` filter from `MarkdownFormatting.NormaliseBlockWhitespace` to avoid allocating an enumerable
  and enumerator on every conversion (#809)
- Removed LINQ from `MarkdownFormatting.Wrap` to reduce allocations when rendering inline formatting (#806)
- Reuse a shared `HtmlParser` instance and pre-build the default tag renderer lookups to reduce allocations and CPU
  overhead when converting many documents (#807)
- To slnx format (#821)

## [8.0.0.21] - 2026-09-04

### Added

- Added optional GitHub-Flavoured Markdown table conversion with alignment and span support (#612)
- OTEL support (#72)
- A GitHub release is now created automatically when a release or hotfix is merged to `master`, using the changelog
  entries as the release notes (#786)
- Support for .NET 9 and .NET 10 (#789)

### Changed

- Now uses AngleSharp to load the HTML into a graph to no longer need Regex for parsing (#68)
- Utilises depth first search to allow elements to know how their ancestors are to allow custom behaviour (#45)
- No longer converts Markdown inside block level elements (#35)

### Fixed

- Replaced the legacy workflow git email address with `baynezy@gmail.com` in GitHub Actions workflows (#692)
- Updated the release tagging workflow to explicitly authenticate tag pushes with the repository automation token so
  tags can still be created when the tagged commit includes workflow changes (#742)
- Reverted the release tagging workflow to use the built-in `GITHUB_TOKEN` instead of the `CREATE_PR_TOKEN` automation
  token, which was being rejected with a 403 permission error when pushing release tags

## [7.1.2.20] - 2025-12-26

### Fixed

- Added global.json to specify .NET SDK 9.0.100 for mutation testing compatibility (#681)

## [7.1.1.19] - 2025-11-10

### Security

- Pinned all third-party GitHub Actions to full commit SHA1 hashes for improved security (#643)
- Fixed all security vulnerabilities reported by SonarCLoud (#647)

## [7.1.0.18] - 2025-11-07

### Changed

- Migrated from HtmlAgilityPack to AngleSharp for HTML parsing (#580)
- Updated test expectations to align with HTML5 standard whitespace handling (#580)
- Upgraded Stryker to 4.8.0 (#600)

## [7.0.7.17] - 2025-08-20

## [7.0.6.15] - 2025-05-28

### Added

- Configuration for GitHub Copilot coding agent (#565)

### Fixed

- Pinned Stryker version to 4.7.0 as there is a bug with 4.8.0 that causes
  the build to fail (#591)

### Removed

- Removed dependency on JetBrains.Annotations (#593)

## [7.0.5.14] - 2025-05-28

## [7.0.4.13] - 2025-05-28

## [7.0.3.11] - 2025-03-18

## [7.0.2.10] - 2025-01-01

## [7.0.1.9] - 2024-09-06

### Added

- Added support extending existing Schemes for customisation
- Migrated to using xUnit and FluentAssertions for testing
- Added code coverage to static analysis

## [7.0.0.8] - 2024-08-15

### Added

- Reverted doxygen publishing action back to original as they have taken
  [my contribution](https://github.com/DenverCoder1/doxygen-github-pages-action/pull/30) and
  [implemented it](https://github.com/DenverCoder1/doxygen-github-pages-action/releases/tag/v2.0.0) in the main repo.
- Dropped support for .Net 7

## [6.2.5.7] - 2024-08-07

### Fixed

- Fixed issue where empty HTML lists would cause a `System.InvalidOperationException`

## [6.2.4.6] - 2024-08-02

### Added

- Added link to doxygen docs in GitHub Pages

### Fixed

- Fixed issue where HTML was allowed in headings

## [6.2.3.6] - 2024-08-02

### Fixed

- Fixed issue with documentation not being published

## [6.2.2.5] - 2024-08-02

### Removed

- Removed old files that are no longer needed

### Added

- Added missing XML docs for classes and methods
- Pushing beta packages to NuGet from `develop` branch
- Added README to NuGet package
- Reinstate document publishing on successful merge to `master`

## [6.2.1.4] - 2024-05-07

### Added

- Upgraded release pipeline to use GitHub Actions

### Fixed

- Fixed recommendations from SonarQube
- Fixed issue with additional empty lists breaking

## [6.2.0.3] - 2023-12-21

### Added

- Added stale issue workflow
- Added allowing strong and b tags to have properties
- Modified all `IReplacers` to have their own concrete implementation

### Fixed

- Remove extra whitespace on lists containing p tags

## [6.1.0.2] - 2023-12-11

### Added

- Support for syntax highlighting on code blocks
- Added CommonMark schema

### Fixed

- Fixed issue with image src for master build status

## [6.0.0.1] - 2023-12-07

### Added

- Upgrade to .Net 8
- Added community labels
- Added support for GitStream
- Switched to NSubstitute from Moq

### Fixed

- Fixed issue with empty lists
- Fixed issues in README
- Fixed NuGet license issue

## [5.1.0] - 2022-09-26

### Added

- Upgraded AppVeyor tests to work with Linux

## [5.0.2] - 2022-02-09

## [5.0.1] - 2021-12-31

### Added

- Signed the assembly with a strong name

### Fixed

- Removed unused methods
- Moved HAP fix to extension method
- Resolved typos
- Update NuGet API key

## [5.0.0] - 2021-11-18

### Added

- Converted unit tests to use Verify.Net
- Upgraded to .Net 6
- Support for dependabot

### Fixed

- Upgraded HAP to latest version

## [4.0.0] - 2021-01-20

### Added

- Started replacing code blocks with triple backticks

### Fixed

- Updated NuGet API key

## [3.4.0] - 2020-10-19

### Added

- Grouped `IReplacer` for easier customisation

## [3.3.1] - 2020-02-23

### Fixed

- Swap incorrect whitespace for closing emphasis

## [3.3.0] - 2020-02-17

### Fixed

- Remove references to Waffle.io

## [3.2.3] - 2019-12-11

### Fixed

- Updated NuGet API key

## [3.2.2] - 2019-12-11

### Added

- Changed list parsing to work with `li`s with no closing tag

### Fixed

- Resolved issue with linter failing on build server
- Removed AppVeyor Slack Integration

## [3.2.1] - 2018-01-26

### Fixed

- Fixed code quality errors from Codacy

## [3.2.0] - 2018-01-24

### Added

- Add support for removing `<script>` tags

## [3.1.1.325] - 2017-12-07

### Fixed

- Fixed bug with test uploading

## [3.1.1] - 2017-12-07

### Added

- Expanded framework support

### Fixed

- Fix markdown linting errors
- Make sure test upload runs even on failure

## [3.1.0] - 2017-09-30

### Added

- Updated docs pertaining to customer conversion
- Added Gitter badge to README
- Configured AppVeyor to run markdown linter
- Updated doxygen to ignore binary files
- Swapped HtmlAgilityPack.Core for HtmlAgilityPack

### Fixed

- Added missing documentation

## [3.0.1] - 2017-09-17

### Added

- Improved validity of Markdown documentation
- Allowed different conversion schemes

## [3.0.0.1] - 2017-06-25

### Fixed

- Fixed NuGet publishing

## [3.0.0] - 2017-06-25

### Added

- Added a width hint to the commit template
- Configured tests to run with NUnit
- Configured GitHub contributing

### Fixed

- Made the tests pass on AppVeyor
- Made build push test results to AppVeyor
- Changed project configuration for NuGet to work
- Stopped doxygen process happening on non-master branches
- Updated configuration to be RELEASE in NuGet pack

## [2.1.3] - 2017-04-30

### Added

- Updated CONTRIBUTING.md
- Added a template for commit messages to the source
- Updated the contributing guidelines to include how to work with the new commit template
- Tidied up the Contributing Guidelines

### Fixed

- Fixed the issue that Doxygen was having creating the documentation

## [2.1.2] - 2016-04-22

### Fixed

- Stopped extra whitespace being created in paragraph tags

## [2.1.1] - 2016-04-13

### Fixed

- Changed build configuration to be release

## [2.1.0] - 2016-04-13

### Added

- Added Slack integration

## [2.0.15] - 2016-03-04

### Added

- Set up auto publishing of documentation on successful build

### Fixed

- Removed incompatible logo

## [2.0.14] - 2016-03-01

### Added

- Added Waffle.io badge to README
- Added licensing information

## [2.0.13] - 2016-02-18

### Fixed

- Configured AppVeyor via yml file
- Added .gitignore to handle NuGet properly
- Allowed environment variable fallback for test path
- Refactored to set test path on setup

## [2.0.12] - 2016-01-14

### Fixed

- Removed dependency on LinqExtensions

## [2.0.11] - 2015-12-22

### Added

- Updated README to properly show build status

## [2.0.9] - 2015-12-07

### Fixed

- Actually fixed whitespace issue
- Fixed broken unit tests

## [2.0.8] - 2015-12-07

### Added

- Removed excessive whitespace for `<blockquote>`

## [2.0.7] - 2015-12-06

### Fixed

- Fixed `<blockquote>` implementation as it was badly flawed

## [2.0.6] - 2015-12-04

### Added

- Added HTML Entity parsing

### Fixed

- Fixed issue with `<p>` tags with attributes
- Updated `<blockquote>` matching
- Fixed `<hr>` issues
- Tightened Regex

## [2.0.5] - 2015-12-03

### Added

- Added support form `DOCTYPE`
- Added support from `<html>` tags
- Added comment removal
- Added support from `<head>` tags
- Added support for `<meta>` tags
- Added support for `<title>` tags
- Added support for `<link>` tags
- Added support for `<body>` tags
- Added support for empty anchors

### Fixed

- Documentation improvements

## [2.0.4] - 2015-12-01

### Added

- Updated README to include links to the demo site

## [2.0.3] - 2015-11-26

### Added

- Removed extra whitespace

## [2.0.2] - 2015-11-22

### Fixed

- Fixed issue with titles with attributes

## [2.0.1.40780] - 2015-11-16

### Fixed

- Fixed whitespace issue

## [2.0.1] - 2015-11-16

### Added

- Added support for converting html files to markdown
- Updated documentation to reflect new file reading capability

## [2.0.0] - 2015-11-16

### Added

- Updated anchor conversion to use `HtmlAgilityPack`
- Added docs to public classes and methods
- Updated `<pre>` conversion to use `HtmlAgilityPack`

### Fixed

- Cleaned up redundant code

## [1.0.7] - 2015-11-14

### Added

- Added whitespace removal

## [1.0.6] - 2015-11-11

### Fixed

- Refactored `<pre>` replacement

## [1.0.5] - 2015-11-10

### Added

- Added NuGet installation instructions
- Added link to AppVeyor public page for project
- Added support for multiline `<code>` blocks

## [1.0.4] - 2015-11-06

### Fixed

- Fixed versioning issue with NuGet dependencies

## [1.0.3] - 2015-10-13

### Added

- Updated documentation
- Updated to use LinqExtensions
- Setup NuGet package restore

### Fixed

- Improved variable naming

## [1.0.2] - 2015-10-10

### Fixed

- Moved replacers into their own namespace

## [1.0.1] - 2015-10-09

### Added

- Added badges to README
- Added support for other attributes in `<a>` tags

## [1.0.0] - 2014-10-13

### Added

- Update README.md
- Added support for pre tags
- Added support for lists
- Updated documentation to include all supported tags
-

## [0.0.2] - 2014-10-13

### Added

- Added `blockquote` support
- Added support for `paragraph` tags
- Added support for `horizontal rule`
- Refactored Elements to be `IReplacers`
- Added support for image tags

## [0.0.1] - 2013-07-04

[unreleased]: https://github.com/baynezy/Html2Markdown/compare/9.1.1.28...HEAD
[9.1.1.28]: https://github.com/baynezy/Html2Markdown/compare/9.1.0.27...9.1.1.28
[9.1.0.27]: https://github.com/baynezy/Html2Markdown/compare/9.0.3.48...9.1.0.27
[9.0.3.48]: https://github.com/baynezy/Html2Markdown/compare/9.0.2.46...9.0.3.48
[9.0.2.46]: https://github.com/baynezy/Html2Markdown/compare/9.0.1.44...9.0.2.46
[9.0.1.44]: https://github.com/baynezy/Html2Markdown/compare/9.0.0.26...9.0.1.44
[9.0.0.26]: https://github.com/baynezy/Html2Markdown/compare/8.1.6.25...9.0.0.26
[8.1.6.25]: https://github.com/baynezy/Html2Markdown/compare/8.1.5.39...8.1.6.25
[8.1.5.39]: https://github.com/baynezy/Html2Markdown/compare/8.1.4.36...8.1.5.39
[8.1.4.36]: https://github.com/baynezy/Html2Markdown/compare/8.1.3.34...8.1.4.36
[8.1.3.34]: https://github.com/baynezy/Html2Markdown/compare/8.1.2.24...8.1.3.34
[8.1.2.24]: https://github.com/baynezy/Html2Markdown/compare/8.1.1.23...8.1.2.24
[8.1.1.23]: https://github.com/baynezy/Html2Markdown/compare/8.1.0.22...8.1.1.23
[8.1.0.22]: https://github.com/baynezy/Html2Markdown/compare/8.0.0.21...8.1.0.22
[8.0.0.21]: https://github.com/baynezy/Html2Markdown/compare/7.1.2.20...8.0.0.21
[7.1.2.20]: https://github.com/baynezy/Html2Markdown/compare/7.1.1.19...7.1.2.20
[7.1.1.19]: https://github.com/baynezy/Html2Markdown/compare/7.1.0.18...7.1.1.19
[7.1.0.18]: https://github.com/baynezy/Html2Markdown/compare/7.0.7.17...7.1.0.18
[7.0.7.17]: https://github.com/baynezy/Html2Markdown/compare/7.0.6.15...7.0.7.17
[7.0.6.15]: https://github.com/baynezy/Html2Markdown/compare/7.0.5.14...7.0.6.15
[7.0.5.14]: https://github.com/baynezy/Html2Markdown/compare/7.0.4.13...7.0.5.14
[7.0.4.13]: https://github.com/baynezy/Html2Markdown/compare/7.0.3.11...7.0.4.13
[7.0.3.11]: https://github.com/baynezy/Html2Markdown/compare/7.0.2.10...7.0.3.11
[7.0.2.10]: https://github.com/baynezy/Html2Markdown/compare/7.0.1.9...7.0.2.10
[7.0.1.9]: https://github.com/baynezy/Html2Markdown/compare/7.0.0.8...7.0.1.9
[7.0.0.8]: https://github.com/baynezy/Html2Markdown/compare/6.2.5.7...7.0.0.8
[6.2.5.7]: https://github.com/baynezy/Html2Markdown/compare/6.2.4.6...6.2.5.7
[6.2.4.6]: https://github.com/baynezy/Html2Markdown/compare/6.2.3.6...6.2.4.6
[6.2.3.6]: https://github.com/baynezy/Html2Markdown/compare/6.2.2.5...6.2.3.6
[6.2.2.5]: https://github.com/baynezy/Html2Markdown/compare/6.2.1.4...6.2.2.5
[6.2.1.4]: https://github.com/baynezy/Html2Markdown/compare/6.2.0.3...6.2.1.4
[6.2.0.3]: https://github.com/baynezy/Html2Markdown/compare/6.1.0.2...6.2.0.3
[6.1.0.2]: https://github.com/baynezy/Html2Markdown/compare/6.0.0.1...6.1.0.2
[6.0.0.1]: https://github.com/baynezy/Html2Markdown/compare/5.1.0...6.0.0.1
[5.1.0]: https://github.com/baynezy/Html2Markdown/compare/5.0.2...5.1.0
[5.0.2]: https://github.com/baynezy/Html2Markdown/compare/5.0.1...5.0.2
[5.0.1]: https://github.com/baynezy/Html2Markdown/compare/5.0.0...5.0.1
[5.0.0]: https://github.com/baynezy/Html2Markdown/compare/4.0.0...5.0.0
[4.0.0]: https://github.com/baynezy/Html2Markdown/compare/3.4.0...4.0.0
[3.4.0]: https://github.com/baynezy/Html2Markdown/compare/3.3.1...3.4.0
[3.3.1]: https://github.com/baynezy/Html2Markdown/compare/3.3.0...3.3.1
[3.3.0]: https://github.com/baynezy/Html2Markdown/compare/3.2.3...3.3.0
[3.2.3]: https://github.com/baynezy/Html2Markdown/compare/3.2.2...3.2.3
[3.2.2]: https://github.com/baynezy/Html2Markdown/compare/3.2.1...3.2.2
[3.2.1]: https://github.com/baynezy/Html2Markdown/compare/3.2.0...3.2.1
[3.2.0]: https://github.com/baynezy/Html2Markdown/compare/3.1.1.325...3.2.0
[3.1.1.325]: https://github.com/baynezy/Html2Markdown/compare/3.1.1...3.1.1.325
[3.1.1]: https://github.com/baynezy/Html2Markdown/compare/3.1.0...3.1.1
[3.1.0]: https://github.com/baynezy/Html2Markdown/compare/3.0.1...3.1.0
[3.0.1]: https://github.com/baynezy/Html2Markdown/compare/3.0.0.1...3.0.1
[3.0.0.1]: https://github.com/baynezy/Html2Markdown/compare/3.0.0...3.0.0.1
[3.0.0]: https://github.com/baynezy/Html2Markdown/compare/2.1.3...3.0.0
[2.1.3]: https://github.com/baynezy/Html2Markdown/compare/2.1.2...2.1.3
[2.1.2]: https://github.com/baynezy/Html2Markdown/compare/2.1.1...2.1.2
[2.1.1]: https://github.com/baynezy/Html2Markdown/compare/2.1.0...2.1.1
[2.1.0]: https://github.com/baynezy/Html2Markdown/compare/2.0.15...2.1.0
[2.0.15]: https://github.com/baynezy/Html2Markdown/compare/2.0.14...2.0.15
[2.0.14]: https://github.com/baynezy/Html2Markdown/compare/2.0.13...2.0.14
[2.0.13]: https://github.com/baynezy/Html2Markdown/compare/2.0.12...2.0.13
[2.0.12]: https://github.com/baynezy/Html2Markdown/compare/2.0.11...2.0.12
[2.0.11]: https://github.com/baynezy/Html2Markdown/compare/2.0.9...2.0.11
[2.0.9]: https://github.com/baynezy/Html2Markdown/compare/2.0.8...2.0.9
[2.0.8]: https://github.com/baynezy/Html2Markdown/compare/2.0.7...2.0.8
[2.0.7]: https://github.com/baynezy/Html2Markdown/compare/2.0.6...2.0.7
[2.0.6]: https://github.com/baynezy/Html2Markdown/compare/2.0.5...2.0.6
[2.0.5]: https://github.com/baynezy/Html2Markdown/compare/2.0.4...2.0.5
[2.0.4]: https://github.com/baynezy/Html2Markdown/compare/2.0.3...2.0.4
[2.0.3]: https://github.com/baynezy/Html2Markdown/compare/2.0.2...2.0.3
[2.0.2]: https://github.com/baynezy/Html2Markdown/compare/2.0.1.40780...2.0.2
[2.0.1.40780]: https://github.com/baynezy/Html2Markdown/compare/2.0.1...2.0.1.40780
[2.0.1]: https://github.com/baynezy/Html2Markdown/compare/2.0.0...2.0.1
[2.0.0]: https://github.com/baynezy/Html2Markdown/compare/1.0.7...2.0.0
[1.0.7]: https://github.com/baynezy/Html2Markdown/compare/1.0.6...1.0.7
[1.0.6]: https://github.com/baynezy/Html2Markdown/compare/1.0.5...1.0.6
[1.0.5]: https://github.com/baynezy/Html2Markdown/compare/1.0.4...1.0.5
[1.0.4]: https://github.com/baynezy/Html2Markdown/compare/1.0.3...1.0.4
[1.0.3]: https://github.com/baynezy/Html2Markdown/compare/1.0.2...1.0.3
[1.0.2]: https://github.com/baynezy/Html2Markdown/compare/1.0.1...1.0.2
[1.0.1]: https://github.com/baynezy/Html2Markdown/compare/1.0.0...1.0.1
[1.0.0]: https://github.com/baynezy/Html2Markdown/compare/0.0.2...1.0.0
[0.0.2]: https://github.com/baynezy/Html2Markdown/compare/0.0.1...0.0.2
[0.0.1]: https://github.com/baynezy/Html2Markdown/compare/6b4b488efd44ded4bcf0af7b3b44167591ff61cd...0.0.1
