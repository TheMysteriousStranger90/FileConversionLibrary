using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

[TestFixture]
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

    [SetUp]
    public void SetUp()
    {
        _converter = new FileConverter(null!, null!, null!, null!, null!, null!, null!, null!,
            new Factories.ConverterFactory(), null);
    }

    private static JsonConversionOptions CsvToJson() => new() { SourceFormat = "csv", TargetFormat = "json" };

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    // ---- Non-seekable input (HTTP request bodies, network streams) ----

    [Test]
    public async Task ConvertStreamToStringAsync_NonSeekableCsvStream_ReturnsJsonArray()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson());

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.GetArrayLength(), Is.EqualTo(2));
        Assert.That(doc.RootElement[0].GetProperty("Name").GetString(), Is.EqualTo("Alice"));
    }

    [Test]
    public async Task ConvertStreamToStringAsync_NonSeekableXmlStream_ReturnsCsv()
    {
        using var input = new NonSeekableStream(Utf8(Xml));
        var options = new CsvConversionOptions { SourceFormat = "xml", TargetFormat = "csv" };

        var csv = await _converter.ConvertStreamToStringAsync(input, options);

        Assert.That(csv, Does.Contain("Alice").And.Contain("Bob"));
    }

    [Test]
    public async Task ConvertStreamToBytesAsync_NonSeekableCsvToYaml_ReturnsUtf8Yaml()
    {
        using var input = new NonSeekableStream(Utf8(Csv));
        var options = new YamlConversionOptions { SourceFormat = "csv", TargetFormat = "yaml" };

        var bytes = await _converter.ConvertStreamToBytesAsync(input, options);

        var yaml = Encoding.UTF8.GetString(bytes);
        Assert.That(yaml, Does.Contain("Alice").And.Contain("Lviv"));
    }

    [Test]
    public async Task ConvertStreamToBytesAsync_NonSeekableCsvToPdf_ReturnsPdf()
    {
        using var input = new NonSeekableStream(Utf8(Csv));
        var options = new PdfConversionOptions { SourceFormat = "csv", TargetFormat = "pdf" };

        var bytes = await _converter.ConvertStreamToBytesAsync(input, options);

        Assert.That(Encoding.ASCII.GetString(bytes, 0, 5), Is.EqualTo("%PDF-"));
    }

    [Test]
    public async Task ConvertStreamAsync_NonSeekableCsvToJson_ReturnsReadableStreamAtStart()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        using var output = await _converter.ConvertStreamAsync(input, CsvToJson());
        using var reader = new StreamReader(output);
        var json = await reader.ReadToEndAsync();

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.GetArrayLength(), Is.EqualTo(2));
    }

    // ---- Seekable input keeps the 1.8 behaviour ----

    [Test]
    public async Task ConvertStreamToStringAsync_SeekableStreamPositionedAtEnd_ConvertsWholeContent()
    {
        using var input = new MemoryStream(Utf8(Csv));
        input.Seek(0, SeekOrigin.End);

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson());

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.GetArrayLength(), Is.EqualTo(2));
    }

    [Test]
    public async Task ConvertStreamToStringAsync_Always_LeavesInputStreamOpen()
    {
        using var input = new NonSeekableStream(Utf8(Csv));

        await _converter.ConvertStreamToStringAsync(input, CsvToJson());

        Assert.That(input.WasDisposed, Is.False);
    }

    [Test]
    public async Task ConvertStreamToStringAsync_Utf8BomCsv_StripsBomFromFirstHeader()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Utf8(Csv)).ToArray();
        using var input = new MemoryStream(bytes);

        var json = await _converter.ConvertStreamToStringAsync(input, CsvToJson());

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement[0].TryGetProperty("Name", out _), Is.True);
    }

    // ---- XML encoding comes from the XML declaration, not from a UTF-8 guess ----

    [Test]
    public async Task ConvertStreamToStringAsync_Latin1DeclaredXml_DecodesAccentedCharacters()
    {
        var xml = """
            <?xml version="1.0" encoding="ISO-8859-1"?>
            <cities><city><name>Bogotá</name></city><city><name>Zürich</name></city></cities>
            """;
        using var input = new MemoryStream(Encoding.Latin1.GetBytes(xml));
        var options = new JsonConversionOptions { SourceFormat = "xml", TargetFormat = "json" };

        var json = await _converter.ConvertStreamToStringAsync(input, options);

        Assert.That(json, Does.Contain("Bogotá").And.Contain("Zürich"));
    }

    [Test]
    public async Task ConvertStreamToStringAsync_XmlToJson_ReturnsDocumentTree()
    {
        using var input = new MemoryStream(Utf8(Xml));
        var options = new JsonConversionOptions { SourceFormat = "xml", TargetFormat = "json" };

        var json = await _converter.ConvertStreamToStringAsync(input, options);

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.GetProperty("people").GetProperty("person").GetArrayLength(), Is.EqualTo(2));
    }

    // ---- Unsupported formats ----

    [Test]
    public void ConvertStreamToStringAsync_UnsupportedTargetFormat_ThrowsNotSupportedException()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new ConversionOptions { SourceFormat = "csv", TargetFormat = "toml" };

        Assert.ThrowsAsync<NotSupportedException>(() => _converter.ConvertStreamToStringAsync(input, options));
    }

    [Test]
    public void ConvertStreamToStringAsync_UnsupportedSourceFormat_ThrowsNotSupportedException()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new ConversionOptions { SourceFormat = "xlsx", TargetFormat = "json" };

        Assert.ThrowsAsync<NotSupportedException>(() => _converter.ConvertStreamToStringAsync(input, options));
    }

    [Test]
    public async Task ConvertStreamToStringAsync_CsvToXml_ProducesWellFormedXml()
    {
        using var input = new MemoryStream(Utf8(Csv));
        var options = new XmlConversionOptions { SourceFormat = "csv", TargetFormat = "xml" };

        var xml = await _converter.ConvertStreamToStringAsync(input, options);

        var doc = XDocument.Parse(xml);
        Assert.That(doc.Root, Is.Not.Null);
        Assert.That(xml, Does.Contain("Alice"));
    }
}
