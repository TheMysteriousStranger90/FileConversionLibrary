using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Wordprocessing;
using FileConversionLibrary.Converters;
using FileConversionLibrary.Models;
using FileConversionLibrary.Models.Options;

namespace FileConversionLibrary.Tests;

[TestFixture]
public class XmlToWordConverterTests
{
    private XmlToWordConverter _converter = null!;
    private XmlData _simpleXmlData = null!;
    private XmlData _complexXmlData = null!;

    [SetUp]
    public void SetUp()
    {
        _converter = new XmlToWordConverter();

        // Simple XML
        var simpleXml = @"<?xml version=""1.0""?>
<products>
    <product id=""1"">
        <name>Widget</name>
        <price>19.99</price>
    </product>
    <product id=""2"">
        <name>Gadget</name>
        <price>29.99</price>
    </product>
</products>";
        _simpleXmlData = new XmlData { Document = XDocument.Parse(simpleXml) };

        // Complex nested XML
        var complexXml = @"<?xml version=""1.0""?>
<company>
    <department name=""Engineering"">
        <employee id=""101"">
            <name>John Doe</name>
            <role>Developer</role>
        </employee>
    </department>
</company>";
        _complexXmlData = new XmlData { Document = XDocument.Parse(complexXml) };
    }

    // ---- Argument guards ----

    [Test]
    public void Convert_NullInput_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _converter.Convert(null!));
    }

    [Test]
    public void Convert_NullDocument_ThrowsArgumentException()
    {
        var data = new XmlData { Document = null! };
        Assert.Throws<ArgumentException>(() => _converter.Convert(data));
    }

    // ---- Default behaviour ----

    [Test]
    public void Convert_DefaultOptions_ReturnsByteArray()
    {
        var result = _converter.Convert(_simpleXmlData);
        Assert.That(result, Is.Not.Null);
        Assert.That(result.Length, Is.GreaterThan(0));
    }

    [Test]
    public void Convert_DefaultOptions_IsValidZipFile()
    {
        var result = _converter.Convert(_simpleXmlData);
        // ZIP/DOCX magic bytes: PK (0x50 0x4B)
        Assert.That(result[0], Is.EqualTo(0x50)); // P
        Assert.That(result[1], Is.EqualTo(0x4B)); // K
    }

    [Test]
    public void Convert_DefaultOptions_ContainsWordDocumentXml()
    {
        var result = _converter.Convert(_simpleXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        Assert.That(documentEntry, Is.Not.Null, "word/document.xml should exist");

        using var reader = new StreamReader(documentEntry!.Open());
        var content = reader.ReadToEnd();
        Assert.That(content, Does.Contain("<w:document"));
    }

    [Test]
    public void Convert_DefaultOptions_ValidDocumentStructure()
    {
        var result = _converter.Convert(_simpleXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        using var docStream = documentEntry!.Open();
        var doc = XDocument.Load(docStream);

        Assert.That(doc.Root, Is.Not.Null);
        Assert.That(doc.Root!.Name.LocalName, Is.EqualTo("document"));
    }

    // ---- Options testing ----

    [Test]
    public void Convert_UseTableTrue_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["useTable"] = true
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    [Test]
    public void Convert_LandscapeOrientation_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["orientation"] = "landscape"
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    [Test]
    public void Convert_CustomFontSize_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["fontSize"] = 14
        };
        var result = _converter.Convert(_simpleXmlData, options);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    [Test]
    public void Convert_HierarchicalView_ProducesValidDocx()
    {
        var options = new Dictionary<string, object>
        {
            ["hierarchicalView"] = true
        };
        var result = _converter.Convert(_complexXmlData, options);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    // ---- Edge cases ----

    [Test]
    public void Convert_EmptyXml_ProducesValidDocx()
    {
        var emptyXml = @"<?xml version=""1.0""?><root></root>";
        var data = new XmlData { Document = XDocument.Parse(emptyXml) };
        var result = _converter.Convert(data);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    [Test]
    public void Convert_SingleElement_ProducesValidDocx()
    {
        var singleXml = @"<?xml version=""1.0""?><root><value>Test</value></root>";
        var data = new XmlData { Document = XDocument.Parse(singleXml) };
        var result = _converter.Convert(data);
        Assert.That(result[0], Is.EqualTo(0x50)); // Still valid ZIP/DOCX
    }

    [Test]
    public void Convert_ComplexNesting_ProducesValidDocx()
    {
        var result = _converter.Convert(_complexXmlData);
        using var stream = new MemoryStream(result);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var documentEntry = archive.GetEntry("word/document.xml");
        Assert.That(documentEntry, Is.Not.Null);
    }

    // ---- Typed options (1.9: title, timestamp, orientation, table styling) ----

#pragma warning disable CS0618 // Headers/Rows are how in-memory callers feed tabular XML to Word
    private static XmlData TabularDocument() => new()
    {
        Document = XDocument.Parse("<items><item><name>Widget</name></item><item><name>Gadget</name></item><item><name>Gizmo</name></item></items>"),
        Headers = ["name"],
        Rows = [["Widget"], ["Gadget"], ["Gizmo"]]
    };
#pragma warning restore CS0618

    [Test]
    public void Convert_ExplicitTitle_ReplacesDefaultTitle()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { Title = "Inventory" });

        var text = OutputInspector.WordText(docx);
        Assert.That(text, Does.Contain("Inventory").And.Not.Contain("XML Data Export"));
    }

    [Test]
    public void Convert_DefaultTypedOptions_KeepsXmlTitleWithoutTimestamp()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions());

        var text = OutputInspector.WordText(docx);
        Assert.That(text, Does.Contain("XML Data Export").And.Not.Contain("CSV Data Export").And.Not.Contain("Generated on"));
    }

    [Test]
    public void Convert_ExplicitTimestamp_AddsUtcStamp()
    {
        var converter = new XmlToWordConverter(new FixedTimeProvider(new DateTimeOffset(2026, 12, 20, 7, 33, 0, TimeSpan.Zero)));

        var docx = converter.Convert(TabularDocument(), new Dictionary<string, object> { ["includeTimestamp"] = true });

        Assert.That(OutputInspector.WordText(docx), Does.Contain("Generated on: 2026-12-20 07:33:00 UTC"));
    }

    [Test]
    public void Convert_LandscapeOrientation_AddsLandscapeSectionAtEnd()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { PageOrientation = "Landscape" });

        var (lastIsSection, orientation) = OutputInspector.WithWordBody(docx, body =>
            (body.LastChild is SectionProperties, body.Descendants<PageSize>().Single().Orient?.Value));
        Assert.That(lastIsSection, Is.True);
        Assert.That(orientation, Is.EqualTo(PageOrientationValues.Landscape));
    }

    [Test]
    public void Convert_IncludeRowNumbers_AddsNumberColumn()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { IncludeRowNumbers = true });

        var firstColumn = OutputInspector.WithWordBody(docx, body =>
            body.Descendants<TableRow>().Select(r => r.Elements<TableCell>().First().InnerText).ToList());
        Assert.That(firstColumn, Is.EqualTo(new[] { "#", "1", "2", "3" }));
    }

    [Test]
    public void Convert_AlternateRowColors_ShadesEverySecondDataRow()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { AlternateRowColors = true });

        var shaded = OutputInspector.WithWordBody(docx, body => body.Descendants<TableRow>().Skip(1)
            .Select(r => r.Descendants<Shading>().Any(s => s.Fill?.Value == "F2F2F2")).ToList());
        Assert.That(shaded, Is.EqualTo(new[] { false, true, false }));
    }

    [Test]
    public void Convert_AddBordersFalse_TableHasNoBorders()
    {
        var docx = new FileConverter().ConvertXmlToWord(TabularDocument(), new WordConversionOptions { AddBorders = false });

        var hasBorders = OutputInspector.WithWordBody(docx, body => body.Descendants<TableBorders>().Any());
        Assert.That(hasBorders, Is.False);
    }
}
