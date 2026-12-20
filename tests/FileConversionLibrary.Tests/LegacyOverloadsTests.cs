using System.Text;
using FileConversionLibrary.Models.Options;

#pragma warning disable xUnit1051 // these tests call the 1.x overloads without CancellationToken on purpose: they are public API

namespace FileConversionLibrary.Tests;

/// <summary>
/// The async overloads without <see cref="CancellationToken"/> are the 1.x public API and must keep working;
/// the rest of the suite uses the cancellable overloads they delegate to.
/// </summary>
public sealed class LegacyOverloadsTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly string _csv;
    private readonly string _xml;

    public LegacyOverloadsTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-legacy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _csv = Path.Combine(_tempDirectory, "in.csv");
        File.WriteAllText(_csv, "name,price\nWidget,19.99\nGadget,5\n");
        _xml = Path.Combine(_tempDirectory, "in.xml");
        File.WriteAllText(_xml, "<items><item><name>Widget</name></item><item><name>Gadget</name></item></items>");
    }

    public void Dispose() => Directory.Delete(_tempDirectory, recursive: true);

    public static TheoryData<string> FileConversions =>
    [
        "csv-json", "csv-pdf", "csv-word", "csv-xml", "csv-yaml",
        "xml-csv", "xml-json", "xml-pdf", "xml-word", "xml-yaml"
    ];

    [Theory]
    [MemberData(nameof(FileConversions))]
    public async Task FileConversion_WithoutCancellationToken_WritesNonEmptyOutput(string conversion)
    {
        var converter = new FileConverter();
        var extension = conversion.Split('-')[1] switch { "word" => "docx", var other => other };
        var output = Path.Combine(_tempDirectory, $"out-{conversion}.{extension}");

        await (conversion switch
        {
            "csv-json" => converter.ConvertCsvToJsonAsync(_csv, output),
            "csv-pdf" => converter.ConvertCsvToPdfAsync(_csv, output),
            "csv-word" => converter.ConvertCsvToWordAsync(_csv, output),
            "csv-xml" => converter.ConvertCsvToXmlAsync(_csv, output),
            "csv-yaml" => converter.ConvertCsvToYamlAsync(_csv, output),
            "xml-csv" => converter.ConvertXmlToCsvAsync(_xml, output),
            "xml-json" => converter.ConvertXmlToJsonAsync(_xml, output),
            "xml-pdf" => converter.ConvertXmlToPdfAsync(_xml, output),
            "xml-word" => converter.ConvertXmlToWordAsync(_xml, output),
            "xml-yaml" => converter.ConvertXmlToYamlAsync(_xml, output),
            _ => throw new ArgumentOutOfRangeException(nameof(conversion))
        });

        Assert.True(new FileInfo(output).Length > 0);
    }

    [Fact]
    public async Task ConvertStreamAsync_WithoutCancellationToken_ReturnsConvertedStream()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));

        using var output = await FileConverter.GetInstance().ConvertStreamAsync(input,
            new JsonConversionOptions { SourceFormat = "csv", TargetFormat = "json" });

        Assert.True(output.Length > 0);
    }

    [Fact]
    public async Task ConvertStreamToBytesAsync_WithoutCancellationToken_ReturnsBytes()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));

        var bytes = await FileConverter.GetInstance().ConvertStreamToBytesAsync(input,
            new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf" });

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_WithoutCancellationToken_ReturnsText()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));

        var yaml = await FileConverter.GetInstance().ConvertStreamToStringAsync(input,
            new YamlConversionOptions { SourceFormat = "csv", TargetFormat = "yaml" });

        Assert.Contains("a: 1", yaml);
    }
}
