using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

public class StreamConverterTests
{
    private const string Csv = "Name,Age,City\nAlice,30,Kyiv\nBob,25,Lviv\n";

    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <people>
          <person><name>Alice</name><age>30</age></person>
          <person><name>Bob</name><age>25</age></person>
        </people>
        """;

    private FileConverter _converter = null!;
    public StreamConverterTests()
    {
        _converter = new FileConverter(null!, null!, null!, null!, null!, null!, null!, null!,
            new Factories.ConverterFactory(), null);
    }

    private static JsonConversionOptions CsvToJson() => new() { SourceFormat = "csv", TargetFormat = "json" };

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    // ---- Non-seekable input (HTTP request bodies, network streams) ----

    [Fact]
    public async Task ConvertStreamToStringAsync_NonSeekableCsvStream_ReturnsJsonArray()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson(), TestContext.Current.CancellationToken);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetArrayLength());
        Assert.Equal("Alice", doc.RootElement[0].GetProperty("Name").GetString());
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_NonSeekableXmlStream_ReturnsCsv()
    {
        using var input = new NonSeekableStream(Utf8(Xml));
        var options = new CsvConversionOptions { SourceFormat = "xml", TargetFormat = "csv" };

        var csv = await _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken);

        Assert.Contains("Alice", csv);
        Assert.Contains("Bob", csv);
    }

    [Fact]
    public async Task ConvertStreamToBytesAsync_NonSeekableCsvToYaml_ReturnsUtf8Yaml()
    {
        using var input = new NonSeekableStream(Utf8(Csv));
        var options = new YamlConversionOptions { SourceFormat = "csv", TargetFormat = "yaml" };

        var bytes = await _converter.ConvertStreamToBytesAsync(input, options, TestContext.Current.CancellationToken);

        var yaml = Encoding.UTF8.GetString(bytes);
        Assert.Contains("Alice", yaml);
        Assert.Contains("Lviv", yaml);
    }

    [Fact]
    public async Task ConvertStreamToBytesAsync_NonSeekableCsvToPdf_ReturnsPdf()
    {
        using var input = new NonSeekableStream(Utf8(Csv));
        var options = new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf" };

        var bytes = await _converter.ConvertStreamToBytesAsync(input, options, TestContext.Current.CancellationToken);

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ConvertStreamAsync_NonSeekableCsvToJson_ReturnsReadableStreamAtStart()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        using var output = await _converter.ConvertStreamAsync(input, CsvToJson(), TestContext.Current.CancellationToken);
        using var reader = new StreamReader(output);
        var json = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetArrayLength());
    }

    // ---- Seekable input keeps the 1.8 behaviour ----

    [Fact]
    public async Task ConvertStreamToStringAsync_SeekableStreamPositionedAtEnd_ConvertsWholeContent()
    {
        using var input = new MemoryStream(Utf8(Csv));
        input.Seek(0, SeekOrigin.End);

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson(), TestContext.Current.CancellationToken);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_Always_LeavesInputStreamOpen()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        await _converter.ConvertStreamToStringAsync(input, CsvToJson(), TestContext.Current.CancellationToken);

        Assert.False(input.WasDisposed);
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_Utf8BomCsv_StripsBomFromFirstHeader()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Utf8(Csv)).ToArray();
        using var input = new MemoryStream(bytes);

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson(), TestContext.Current.CancellationToken);

        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement[0].TryGetProperty("Name", out _));
    }

    // ---- XML encoding comes from the XML declaration, not from a UTF-8 guess ----

    [Fact]
    public async Task ConvertStreamToStringAsync_Latin1DeclaredXml_DecodesAccentedCharacters()
    {
        var xml = """
            <?xml version="1.0" encoding="ISO-8859-1"?>
            <cities><city><name>Bogotá</name></city><city><name>Zürich</name></city></cities>
            """;
        using var input = new MemoryStream(Encoding.Latin1.GetBytes(xml));
        var options = new JsonConversionOptions { SourceFormat = "xml", TargetFormat = "json" };

        var json = await _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken);

        Assert.Contains("Bogotá", json);
        Assert.Contains("Zürich", json);
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_XmlToJson_ReturnsDocumentTree()
    {
        using var input = new MemoryStream(Utf8(Xml));
        var options = new JsonConversionOptions { SourceFormat = "xml", TargetFormat = "json" };

        var json = await _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetProperty("people").GetProperty("person").GetArrayLength());
    }

    // ---- Unsupported formats ----

    [Fact]
    public async Task ConvertStreamToStringAsync_UnsupportedTargetFormat_ThrowsNotSupportedException()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new ConversionOptions { SourceFormat = "csv", TargetFormat = "toml" };

        await Assert.ThrowsAsync<NotSupportedException>(() => _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_UnsupportedSourceFormat_ThrowsNotSupportedException()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new ConversionOptions { SourceFormat = "xlsx", TargetFormat = "json" };

        await Assert.ThrowsAsync<NotSupportedException>(() => _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConvertStreamToStringAsync_CsvToXml_ProducesWellFormedXml()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new XmlConversionOptions { SourceFormat = "csv", TargetFormat = "xml" };

        var xml = await _converter.ConvertStreamToStringAsync(input, options, TestContext.Current.CancellationToken);

        var doc = XDocument.Parse(xml);
        Assert.NotNull(doc.Root);
        Assert.Contains("Alice", xml);
    }
}
