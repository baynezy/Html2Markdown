using System;
using System.IO;
using System.Reflection;

namespace Html2Markdown.Test;

public class ConvertFromFileTest
{
    private readonly string _testPath = TestPath();

    [Fact]
    public Task ConvertFile_WhenReadingInHtmlFile_ThenConvertToMarkdown()
    {
        var sourcePath = Path.Combine(_testPath, "TestHtml.txt");

        return CheckFileConversion(sourcePath);
    }

    [Fact]
    public Task ConvertFile_WhenFileHasMixedLineEndings_ThenStandardiseThemBeforeConverting()
    {
        var sourcePath = Path.Combine(_testPath, "TestHtmlMixedLineEndings.txt");

        return CheckFileConversion(sourcePath);
    }

    [Fact]
    public void ConvertFile_WhenFileEndsWithCarriageReturn_ThenStandardisesAndConvertsSuccessfully()
    {
        var tempPath = Path.GetTempFileName();
        try
        {
            File.WriteAllText(tempPath, "<strong>Hello</strong>\r");

            var converter = new Converter();
            var result = converter.ConvertFile(tempPath);

            result.Should()
                .Be("**Hello**");
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("plain", "plain")]
    [InlineData("\r\n", "\n")]
    [InlineData("\r", "\n")]
    [InlineData("\n", "\n")]
    [InlineData("a\r\nb\rc\nd", "a\nb\nc\nd")]
    [InlineData("\r\n\r\n\r\nx\r", "\n\n\nx\n")]
    [InlineData("\r\r\n\n", "\n\n\n")]
    public void StandardiseWhitespace_WhenLineEndingsVary_ThenUsesEnvironmentNewLine(string html, string expected)
    {
        // arrange
        var method = typeof(Converter).GetMethod("StandardiseWhitespace", BindingFlags.NonPublic | BindingFlags.Static)!;

        // act
        var result = method.Invoke(null, [html]);

        // assert
        result.Should()
            .Be(expected.Replace("\n", Environment.NewLine));
    }

    private static string TestPath()
    {
        var environmentPath = System.Environment.GetEnvironmentVariable("TestPath");

        return environmentPath ?? Path.Combine("..", "..", "..", "Files");
    }

    private static Task CheckFileConversion(string path)
    {
        var converter = new Converter();

        var result = converter.ConvertFile(path);

        return Verifier.Verify(result);
    }
}