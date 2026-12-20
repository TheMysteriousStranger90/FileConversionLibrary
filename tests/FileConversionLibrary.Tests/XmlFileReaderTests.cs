using System.Xml;
using FileConversionLibrary.Exceptions;
using FileConversionLibrary.Readers;

#pragma warning disable CS0618 // the reader still fills the obsolete XmlData.Headers/Rows; the tests check that contract

namespace FileConversionLibrary.Tests;

[TestFixture]
public class XmlFileReaderTests
{
    private string _tempDirectory = null!;
    private XmlFileReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "fcl-xmlreader-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _reader = new XmlFileReader();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(_tempDirectory, name);
        File.WriteAllText(path, content);
        return path;
    }

    // ---- Valid input keeps working ----

    [Test]
    public async Task ReadAsync_ValidXml_ReturnsDocumentHeadersAndRows()
    {
        var path = WriteFile("valid.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <products>
              <product id="1"><name>Widget</name><price>19.99</price></product>
              <product id="2"><name>Gadget</name><price>29.99</price></product>
            </products>
            """);

        var result = await _reader.ReadAsync(path);

        Assert.That(result.RootElementName, Is.EqualTo("products"));
        Assert.That(result.Headers, Is.EquivalentTo(new[] { "attr_id", "name", "price" }));
        Assert.That(result.Rows, Has.Count.EqualTo(2));
        Assert.That(result.Document.Root!.Elements("product").Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task ReadAsync_EscapedCharacters_KeepsDecodedText()
    {
        var path = WriteFile("escaped.xml",
            "<root><item><text>a &lt;b&gt; &amp; c</text></item><item><text>x</text></item></root>");

        var result = await _reader.ReadAsync(path);

        var texts = result.Document.Root!.Elements("item").Select(e => e.Element("text")!.Value).ToList();
        Assert.That(texts[0], Is.EqualTo("a <b> & c"));
    }

    // ---- DTD processing is prohibited (XXE / entity expansion) ----

    [Test]
    public void ReadAsync_InternalEntityDeclaration_ThrowsXmlException()
    {
        var path = WriteFile("entity.xml", """
            <?xml version="1.0"?>
            <!DOCTYPE root [ <!ENTITY injected "EXPANDED-ENTITY"> ]>
            <root><item><value>&injected;</value></item><item><value>2</value></item></root>
            """);

        Assert.ThrowsAsync<XmlException>(() => _reader.ReadAsync(path));
    }

    [Test]
    public void ReadAsync_BillionLaughs_ThrowsXmlException()
    {
        var path = WriteFile("lol.xml", """
            <?xml version="1.0"?>
            <!DOCTYPE lolz [
              <!ENTITY lol "lol">
              <!ENTITY lol1 "&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;">
              <!ENTITY lol2 "&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;&lol1;">
              <!ENTITY lol3 "&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;">
            ]>
            <lolz><a>&lol3;</a><a>x</a></lolz>
            """);

        Assert.ThrowsAsync<XmlException>(() => _reader.ReadAsync(path));
    }

    [Test]
    public void ReadAsync_ExternalEntity_ThrowsAndDoesNotReadReferencedFile()
    {
        var secretPath = WriteFile("secret.txt", "TOP-SECRET-CONTENT");
        var secretUri = new Uri(secretPath).AbsoluteUri;
        var path = WriteFile("xxe.xml", $"""
            <?xml version="1.0"?>
            <!DOCTYPE root [ <!ENTITY xxe SYSTEM "{secretUri}"> ]>
            <root><item><value>&xxe;</value></item><item><value>2</value></item></root>
            """);

        var ex = Assert.ThrowsAsync<XmlException>(() => _reader.ReadAsync(path));

        Assert.That(ex!.Message, Does.Not.Contain("TOP-SECRET-CONTENT"));
    }

    [Test]
    public void ReadAsync_DoctypeWithoutEntities_ThrowsXmlException()
    {
        var path = WriteFile("doctype.xml", """
            <?xml version="1.0"?>
            <!DOCTYPE root SYSTEM "http://example.invalid/root.dtd">
            <root><item><value>1</value></item><item><value>2</value></item></root>
            """);

        Assert.ThrowsAsync<XmlException>(() => _reader.ReadAsync(path));
    }

    [Test]
    public void ConvertXmlToJsonAsync_DtdInInput_ThrowsFileConversionExceptionAndWritesNothing()
    {
        var input = WriteFile("entity.xml", """
            <?xml version="1.0"?>
            <!DOCTYPE root [ <!ENTITY injected "EXPANDED-ENTITY"> ]>
            <root><item><value>&injected;</value></item><item><value>2</value></item></root>
            """);
        var output = Path.Combine(_tempDirectory, "out.json");
        var converter = new FileConverter();

        var ex = Assert.ThrowsAsync<FileConversionException>(() => converter.ConvertXmlToJsonAsync(input, output));

        Assert.That(ex!.InnerException, Is.InstanceOf<XmlException>());
        Assert.That(File.Exists(output), Is.False);
    }

    [Test]
    public void ConvertStreamToStringAsync_DtdInInput_ThrowsXmlException()
    {
        var xml = """
            <?xml version="1.0"?>
            <!DOCTYPE root [ <!ENTITY injected "EXPANDED-ENTITY"> ]>
            <root><item><value>&injected;</value></item><item><value>2</value></item></root>
            """;
        using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        var options = new FileConversionLibrary.Models.Options.JsonConversionOptions
        {
            SourceFormat = "xml",
            TargetFormat = "json"
        };
        var converter = new FileConverter();

        Assert.ThrowsAsync<XmlException>(() => converter.ConvertStreamToStringAsync(input, options));
    }

    // ---- Lenient fallback for malformed (non-DTD) XML is kept ----

    [Test]
    public async Task ReadAsync_MalformedXmlWithoutDtd_UsesFallbackParser()
    {
        var path = WriteFile("malformed.xml",
            "<root><item><name>A</name></item><item><name>B</name></item>");

        var result = await _reader.ReadAsync(path);

        Assert.That(result.Rows, Is.Not.Empty);
    }

    // ---- The handler hears about failures only, never about successful recovery ----

    private sealed class CountingHandler : FileConversionLibrary.Interfaces.IExceptionHandler
    {
        public List<Exception> Received { get; } = [];

        public void Handle(Exception exception) => Received.Add(exception);
    }

    [Test]
    public async Task ReadAsync_MalformedXmlRecoveredByFallback_DoesNotNotifyHandler()
    {
        var handler = new CountingHandler();
        var path = WriteFile("malformed.xml", "<root><item><name>A</name></item><item><name>B</name></item>");

        await new XmlFileReader(handler).ReadAsync(path);

        Assert.That(handler.Received, Is.Empty);
    }

    [Test]
    public void ReadAsync_DtdDocument_NotifiesHandlerOnce()
    {
        var handler = new CountingHandler();
        var path = WriteFile("dtd.xml", "<!DOCTYPE r [<!ENTITY e \"x\">]><r><a>&e;</a><a>2</a></r>");

        Assert.ThrowsAsync<XmlException>(() => new XmlFileReader(handler).ReadAsync(path));

        Assert.That(handler.Received, Has.Count.EqualTo(1));
    }
}
